using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Files;

/// <summary>
/// IMessageTemplates sobre <c>.ai/_shared/templates/hooks/{hook}/{key}.md</c>. O comentario
/// HTML no topo do arquivo (proposito + variaveis) e removido antes do uso — mesmo padrao dos
/// templates do ask-ai.
///
/// <para>Sem template nao ha mensagem inventada: devolve um aviso apontando o arquivo que
/// falta. Encher esse buraco com uma copia do texto em C# foi o que deixou instrucao morta
/// circulando por meses.</para>
/// </summary>
public sealed partial class FileMessageTemplates(IWorkspace workspace) : IMessageTemplates
{
  [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
  private static partial Regex HtmlCommentRegex();

  public string Load(string hook, string key)
  {
    try
    {
      var path = Path.Combine(workspace.ProjectRoot, ".ai", "_shared", "templates", "hooks", hook, $"{key}.md");
      var raw = workspace.ReadFile(path);
      if (raw is null) return Missing(hook, key);

      var text = HtmlCommentRegex().Replace(raw, string.Empty).Trim();
      return text.Length > 0 ? text : Missing(hook, key);
    }
    catch (Exception)
    {
      return Missing(hook, key);
    }
  }

  private static string Missing(string hook, string key) =>
    $"[{hook}] mensagem indisponivel: falta .ai/_shared/templates/hooks/{hook}/{key}.md";
}
