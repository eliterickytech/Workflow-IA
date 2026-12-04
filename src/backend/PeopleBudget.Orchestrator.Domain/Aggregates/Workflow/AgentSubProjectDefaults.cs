namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Mapeamento de "agente -> subprojeto default" para casos em que o papel do
/// agente e UNAMBIGUOUS (so trabalha em 1 subprojeto). Quando o hook esquece
/// de passar --sub-project-name, o backend aplica esse default.
///
/// Multi-alvo (ExpertDeveloper, SystemsArchitect, ProductOwner...) NAO entram
/// aqui — devem ser declarados explicitamente pelo agente.
/// </summary>
public static class AgentSubProjectDefaults
{
  private static readonly Dictionary<string, string> Defaults =
    new(StringComparer.OrdinalIgnoreCase)
    {
      ["FrontendSpecialist"] = "FrontEnd",
      ["TestAutomation"] = "UI-Automation",
    };

  /// <summary>Retorna o nome do subprojeto default para o agente, ou null se
  /// nao houver mapping (caso multi-alvo).</summary>
  public static string? GetSubProjectFor(string agentName) =>
    string.IsNullOrWhiteSpace(agentName) ? null
    : Defaults.TryGetValue(agentName, out var name) ? name : null;
}
