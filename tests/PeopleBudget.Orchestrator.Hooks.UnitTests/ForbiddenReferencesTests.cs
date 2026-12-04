using System.Reflection;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Nenhum arquivo versionado cita a instituicao proibida (RIC-278). O termo e montado em partes
/// para que este proprio arquivo nao o contenha.
///
/// <para>A referencia entrou sem ninguem escrever a palavra: o <c>~/.npmrc</c> de uma maquina
/// apontava o npm para o Nexus privado dessa instituicao, e um <c>npm install</c> no Portal gravou
/// 95 enderecos desse Nexus no <c>package-lock.json</c>. Alem de citar a instituicao, o lock
/// passava a depender de um registro privado de terceiro para instalar. O
/// <c>src/frontend/.npmrc</c> fixa o registro publico; este teste pega o que escapar.</para>
/// </summary>
public class ForbiddenReferencesTests
{
  private static readonly string[] ForbiddenTerms = [string.Concat("se", "brae")];

  private static readonly string[] SkippedDirectories =
    [".git", "node_modules", "bin", "obj", "dist", "TestResults", "data", ".claude", ".codex", ".gemini", ".vs"];

  private static readonly string[] TextExtensions =
  [
    ".cs", ".csproj", ".sln", ".props", ".targets", ".json", ".md", ".ts", ".tsx", ".js", ".mjs", ".cjs",
    ".css", ".html", ".yml", ".yaml", ".xml", ".config", ".npmrc", ".txt", ".ps1", ".sh", ".mmd",
  ];

  [Fact]
  public void NenhumArquivoDoRepositorioCitaTermoProibido()
  {
    var root = RepositoryRoot();
    var hits = Files(root)
      .Where(file => TextExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)
                     || Path.GetFileName(file).StartsWith('.'))
      .Where(file => ForbiddenTerms.Any(term => File.ReadAllText(file).Contains(term, StringComparison.OrdinalIgnoreCase)))
      .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
      .ToList();

    Assert.True(hits.Count == 0, "Referencia proibida em: " + string.Join(", ", hits));
  }

  private static IEnumerable<string> Files(string root)
  {
    var pending = new Stack<string>([root]);
    while (pending.Count > 0)
    {
      var directory = pending.Pop();
      foreach (var file in Directory.EnumerateFiles(directory))
        yield return file;

      foreach (var child in Directory.EnumerateDirectories(directory))
      {
        var relative = Path.GetRelativePath(root, child).Replace('\\', '/') + "/";
        if (SkippedDirectories.Contains(Path.GetFileName(child))) continue;
        if (relative.StartsWith(".ai/", StringComparison.Ordinal) && !IsVersionedAiFolder(relative)) continue;
        pending.Push(child);
      }
    }
  }

  /// <summary>Em <c>.ai/</c> so skills e templates compartilhados sao versionados; o resto e projecao do banco.</summary>
  private static bool IsVersionedAiFolder(string relative)
    => relative == ".ai/_shared/"
       || relative.StartsWith(".ai/_shared/skills/", StringComparison.Ordinal)
       || relative.StartsWith(".ai/_shared/templates/", StringComparison.Ordinal);

  private static string RepositoryRoot()
  {
    var directory = new DirectoryInfo(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);
    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))
        && Directory.Exists(Path.Combine(directory.FullName, ".ai")))
        return directory.FullName;
      directory = directory.Parent;
    }

    throw new InvalidOperationException("Raiz do repositorio nao encontrada.");
  }
}
