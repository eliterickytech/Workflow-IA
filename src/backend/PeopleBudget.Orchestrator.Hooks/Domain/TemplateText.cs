namespace PeopleBudget.Orchestrator.Hooks.Domain;

/// <summary>
/// Substituicao de placeholders {{NOME}} em templates de mensagem — PURO
/// (string -> string). Os templates vem de .ai/_shared/templates/hooks/ (via porta na
/// Application) ou dos fallbacks embutidos nas regras/hooks.
/// </summary>
public static class TemplateText
{
  public static string Substitute(string template, params (string Name, string Value)[] vars)
  {
    var result = template;
    foreach (var (name, value) in vars)
      result = result.Replace("{{" + name + "}}", value, StringComparison.Ordinal);
    return result;
  }
}
