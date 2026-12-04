using System.Reflection;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Nenhum link relativo da documentacao versionada aponta para arquivo inexistente (RIC-276).
///
/// <para>Em 23/09/2026 havia 863 links quebrados, 738 deles para arquivos <c>.cs</c> que se
/// moveram ou foram apagados. Documentacao errada e instrucao errada: num harness o LLM segue
/// o link. Sem verificacao automatica o numero so crescia, porque renomear uma classe nao avisa
/// ninguem que tres paginas de <c>docs/</c> apontavam para ela.</para>
///
/// <para>Ficam de fora, de proposito, os alvos que so existem depois da Sincronizacao do
/// Ambiente: projecoes do banco (agentes, guardrails, instrucoes, templates, pastas por projeto
/// em <c>.ai/</c>), os snapshots locais em <c>storage/</c> e os artefatos de atividade em <c>data/</c>. Eles nao estao no git, e exigir
/// que existam faria o teste depender da maquina.</para>
/// </summary>
public class DocsLinksTests
{
  private static readonly string[] SkippedDirectories =
    [".git", "node_modules", "bin", "obj", "dist", "TestResults", "data", "storage", ".claude", ".codex", ".gemini"];

  /// <summary>Pastas que so existem no disco, materializadas pelo sync (RIC-281): o conteudo
  /// delas e o do banco e os links sao relativos ao destino, nao a pasta espelho.</summary>
  private static readonly string[] SkippedRelativePrefixes = [".github/skills/", ".ai/_shared/skills/"];

  private static readonly string[] ProjectionPrefixes =
  [
    ".ai/_shared/agents/",
    ".ai/_shared/guardrails/",
    ".ai/_shared/instructions/",
    ".ai/_shared/templates/",
    ".ai/hooks/",
    "AGENTS.md/",
    "data/",
  ];

  [Fact]
  public void LinksRelativosDaDocumentacao_ApontamParaArquivosQueExistem()
  {
    var root = RepositoryRoot();
    var broken = MarkdownFiles(root)
      .SelectMany(file => BrokenLinks(root, file))
      .ToList();

    Assert.True(
      broken.Count == 0,
      $"{broken.Count} link(s) quebrado(s). Corrija o caminho ou, se o alvo foi removido, troque o link por `Nome` (arquivo removido):\n"
      + string.Join("\n", broken.Take(40)));
  }

  [Theory]
  [InlineData("[a](../x.md)", "../x.md")]
  [InlineData("[a](x.md#secao)", "x.md")]
  [InlineData("[a](x%20y.md \"titulo\")", "x y.md")]
  public void ExtraiOAlvoDoLink(string markdown, string expected)
    => Assert.Equal([expected], Targets(markdown));

  [Theory]
  [InlineData("[a](https://x.com/y.md)")]
  [InlineData("[a](#ancora)")]
  [InlineData("[a](.ai/<slug>/config.json)")]
  [InlineData("`[a](nao-e-link.md)`")]
  [InlineData("```\n[a](dentro-de-bloco.md)\n```")]
  public void IgnoraExternoAncoraPlaceholderECodigo(string markdown)
    => Assert.Empty(Targets(markdown));

  private static IEnumerable<string> MarkdownFiles(string root)
  {
    var pending = new Stack<string>([root]);
    while (pending.Count > 0)
    {
      var directory = pending.Pop();
      foreach (var file in Directory.EnumerateFiles(directory, "*.md"))
        yield return file;

      foreach (var child in Directory.EnumerateDirectories(directory))
      {
        var relative = Relative(root, child) + "/";
        if (SkippedDirectories.Contains(Path.GetFileName(child))) continue;
        if (SkippedRelativePrefixes.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal))) continue;
        if (relative.StartsWith(".ai/", StringComparison.Ordinal) && !IsVersionedAiFolder(relative)) continue;
        pending.Push(child);
      }
    }
  }

  /// <summary>Em <c>.ai/</c> so skills e templates compartilhados sao versionados.</summary>
  private static bool IsVersionedAiFolder(string relative)
    => relative == ".ai/_shared/"
       || relative.StartsWith(".ai/_shared/skills/", StringComparison.Ordinal)
       || relative.StartsWith(".ai/_shared/templates/", StringComparison.Ordinal);

  private static IEnumerable<string> BrokenLinks(string root, string file)
  {
    var directory = Path.GetDirectoryName(file)!;
    var portalRoutes = Relative(root, file).StartsWith("docs/manual/", StringComparison.Ordinal)
      ? PortalRoutes(root) : new HashSet<string>();
    foreach (var target in Targets(File.ReadAllText(file)))
    {
      if (portalRoutes.Contains(target.Split('?')[0])) continue;
      var full = Path.GetFullPath(Path.Combine(directory, target));
      if (File.Exists(full) || Directory.Exists(full)) continue;

      var relative = Relative(root, full);
      if (IsProjection(relative)) continue;

      yield return $"{Relative(root, file)} -> {target}";
    }
  }

  private static HashSet<string> PortalRoutes(string root)
  {
    var app = File.ReadAllText(Path.Combine(root, "src/frontend/src/App.tsx"));
    var routes = Regex.Matches(app, "<Route\\s+path=\"([^\"]+)\"")
      .Select(match => "/" + match.Groups[1].Value.TrimStart('/'))
      .Where(path => !path.Contains(':') && !path.Contains('*'))
      .ToHashSet(StringComparer.Ordinal);
    routes.Add("/");
    return routes;
  }

  [Fact]
  public void ManualRoutes_AreValidatedAgainstTheActualRouter()
  {
    var routes = PortalRoutes(RepositoryRoot());
    Assert.Contains("/execution_memories", routes);
    Assert.Contains("/settings/personal", routes);
    Assert.DoesNotContain("/rota-inexistente", routes);
  }

  private static bool IsProjection(string relative)
    => ProjectionPrefixes.Any(prefix => (relative + "/").StartsWith(prefix, StringComparison.Ordinal))
       || Regex.IsMatch(relative, "^\\.ai/(?!_shared/)[^/]+(/|$)");

  private static IReadOnlyList<string> Targets(string markdown)
  {
    var text = Regex.Replace(markdown, "```.*?```", string.Empty, RegexOptions.Singleline);
    text = Regex.Replace(text, "`[^`\\n]*`", string.Empty);

    var targets = new List<string>();
    foreach (Match link in Regex.Matches(text, "\\]\\(([^)\\s]+)(?:\\s+\"[^\"]*\")?\\)"))
    {
      var raw = link.Groups[1].Value;
      if (Regex.IsMatch(raw, "^(?:[a-z][a-z0-9+.-]*:|#)", RegexOptions.IgnoreCase)) continue;
      if (raw.Contains('<') || raw.Contains('{')) continue;

      var path = raw.Split('#')[0];
      if (path.Length == 0) continue;
      targets.Add(Uri.UnescapeDataString(path));
    }

    return targets;
  }

  private static string Relative(string root, string path)
    => Path.GetRelativePath(root, path).Replace('\\', '/');

  private static string RepositoryRoot()
  {
    var directory = new DirectoryInfo(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);
    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "CLAUDE.md"))
        && Directory.Exists(Path.Combine(directory.FullName, ".ai")))
        return directory.FullName;
      directory = directory.Parent;
    }

    throw new InvalidOperationException("Raiz do repositorio nao encontrada.");
  }
}
