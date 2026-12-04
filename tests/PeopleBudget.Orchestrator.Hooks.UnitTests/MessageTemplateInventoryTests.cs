using System.Reflection;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Inventario dos templates de mensagem. Desde que o fallback embutido saiu, o
/// <c>.ai/_shared/templates/hooks/{hook}/{key}.md</c> e a fonte UNICA do texto que o usuario le —
/// entao um <c>Load</c> sem arquivo correspondente vira mensagem de erro na tela, e nao mais uma
/// constante silenciosa que ninguem sabia estar desatualizada.
///
/// <para>O fallback existia justamente para isso nao acontecer, e o preco foi pior: os templates
/// ja apontavam para <c>ma-hooks</c> enquanto as constantes ainda mandavam rodar
/// <c>python .ai/_shared/tools/track_activity.py</c>, apagado na RIC-76. Duas fontes para a mesma
/// frase, uma delas mentindo por meses, e nada acusando.</para>
/// </summary>
public class MessageTemplateInventoryTests
{
  [Fact]
  public void TodoLoadTemTemplateCorrespondente()
  {
    var faltando = new List<string>();

    foreach (var (hook, key, origem) in TemplateLoadCalls())
    {
      var path = Path.Combine(
        RepositoryRoot(), ".ai", "_shared", "templates", "hooks", hook, $"{key}.md");

      if (!File.Exists(path) && !File.Exists(RepositoryMessageTemplates.SeedPath(hook, key)))
        faltando.Add($"{hook}/{key}.md  (usado em {origem})");
    }

    Assert.True(
      faltando.Count == 0,
      "Load() sem template correspondente — a mensagem vira aviso de arquivo ausente na tela.\n"
      + "A familia 'templates' e DbToFile: cadastre em Modelos de Prompt no Portal com "
      + "groupBy 'file-template' e nome '_shared/templates/hooks/{hook}/{key}.md'. Criar o .md "
      + "na mao nao resolve — o sync sobrescreve pelo banco.\n  "
      + string.Join("\n  ", faltando));
  }

  [Fact]
  public void NenhumHookCarregaInstrucaoDeFerramentaAposentada()
  {
    var hooksDir = Path.Combine(
      RepositoryRoot(), "src", "backend", "PeopleBudget.Orchestrator.Hooks");

    var templatesDir = Path.Combine(RepositoryRoot(), ".ai", "_shared", "templates", "hooks");

    var ofensores = Directory
      .EnumerateFiles(hooksDir, "*.cs", SearchOption.AllDirectories)
      .Concat(Directory.Exists(templatesDir)
        ? Directory.EnumerateFiles(templatesDir, "*.md", SearchOption.AllDirectories)
        : [])
      .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                  && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
      .Where(file => Regex.IsMatch(
        File.ReadAllText(file),
        @"python\s+[\w./\\-]*\.py|rode\s+\w+\.py"))
      .Select(file => Path.GetRelativePath(RepositoryRoot(), file))
      .ToList();

    Assert.True(
      ofensores.Count == 0,
      "Hook ou template manda rodar ferramenta Python aposentada na RIC-76. O comando atual e "
      + "`ma-hooks track_activity <subcomando>`:\n  " + string.Join("\n  ", ofensores));
  }

  /// <summary>Pares (hook, key) de cada <c>templates.Load(...)</c> no codigo dos hooks. O primeiro
  /// argumento costuma ser <c>Name</c>, entao resolve-se pelo <c>Name =&gt; "..."</c> do arquivo.</summary>
  private static IEnumerable<(string Hook, string Key, string Origem)> TemplateLoadCalls()
  {
    var applicationDir = Path.Combine(
      RepositoryRoot(), "src", "backend", "PeopleBudget.Orchestrator.Hooks", "Application");

    var files = new[] { "Hooks", "Services", "Tools" }
      .Select(sub => Path.Combine(applicationDir, sub))
      .Where(Directory.Exists)
      .SelectMany(dir => Directory.EnumerateFiles(dir, "*.cs"));

    foreach (var file in files)
    {
      var content = File.ReadAllText(file);

      var nameMatch = Regex.Match(content, @"public\s+string\s+Name\s*=>\s*""(?<name>[a-z0-9_]+)""");
      var hookName = nameMatch.Success ? nameMatch.Groups["name"].Value : null;

      foreach (Match call in Regex.Matches(
        content, @"templates\.Load\(\s*(?<hook>Name|""[a-z0-9_]+"")\s*,\s*""(?<key>[a-z0-9\-]+)""\s*\)"))
      {
        var isName = call.Groups["hook"].Value == "Name";
        if (isName && hookName is null) continue;
        var hook = isName ? hookName! : call.Groups["hook"].Value.Trim('"');

        yield return (hook, call.Groups["key"].Value, Path.GetFileName(file));
      }
    }
  }

  private static string RepositoryRoot()
  {
    var directory = new DirectoryInfo(
      Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "CLAUDE.md"))
        && Directory.Exists(Path.Combine(directory.FullName, ".ai")))
      {
        return directory.FullName;
      }
      directory = directory.Parent;
    }

    throw new InvalidOperationException("Raiz do repositorio nao encontrada (CLAUDE.md + .ai/).");
  }
}
