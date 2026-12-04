using System.Reflection;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// <see cref="IMessageTemplates"/> que le os templates REAIS de
/// <c>.ai/_shared/templates/hooks/</c>, para o teste afirmar sobre o texto que o usuario
/// enxerga de verdade.
///
/// <para>Antes os testes usavam um substituto que devolvia o fallback embutido no C#. Isso
/// verificava a copia, nao o original: os templates ja diziam <c>ma-hooks</c> enquanto as
/// constantes ainda mandavam rodar um script apagado na RIC-76, e a suite passava verde nos
/// dois casos. Ler o arquivo fecha essa brecha — mudar o texto no .md sem revisar a
/// expectativa quebra o teste, que e o efeito desejado.</para>
/// </summary>
public sealed partial class RepositoryMessageTemplates : IMessageTemplates
{
  [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
  private static partial Regex HtmlCommentRegex();

  public string Load(string hook, string key)
  {
    var path = Path.Combine(
      RepositoryRoot(), ".ai", "_shared", "templates", "hooks", hook, $"{key}.md");
    if (!File.Exists(path)) path = SeedPath(hook, key);

    if (!File.Exists(path))
      throw new FileNotFoundException(
        $"Template '{hook}/{key}.md' nao existe em disco. A familia 'templates' e DbToFile: "
        + "cadastre em Modelos de Prompt no Portal e deixe o sync materializar. "
        + "O MessageTemplateInventoryTests cobre isso.", path);

    return HtmlCommentRegex().Replace(File.ReadAllText(path), string.Empty).Trim();
  }

  /// <summary>
  /// Semente da migration para template novo ainda nao projetado na <c>.ai/</c>: a migration
  /// grava no banco e a Sincronizacao do Ambiente materializa o arquivo. Ate la a semente e a
  /// unica copia do texto no repositorio, e e ela que o teste confere.
  /// </summary>
  internal static string SeedPath(string hook, string key)
    => Path.Combine(RepositoryRoot(), "src", "backend", "PeopleBudget.Orchestrator.Migrations",
      "Seed", "hook-templates", hook, $"{key}.md");

  internal static string RepositoryRoot()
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
