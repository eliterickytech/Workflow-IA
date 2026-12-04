using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>
/// Le o board do Jira do usuario para alimentar o Painel Jira. Leitura ao vivo:
/// nao ha espelho no Mongo, entao a credencial e o estado do Jira sao parte do
/// contrato de erro.
/// </summary>
public interface IJiraSprintReader
{
  /// <summary>Issues da sprint ou do periodo, sem sub-tarefas.</summary>
  Task<JiraSprintReadResult> GetSprintSnapshotAsync(
    string userId, JiraSprintQuery query, CancellationToken ct = default);

  /// <summary>Historico das issues informadas, lido do changelog. Chamada separada e sob
  /// demanda: o changelog do Jira vem inteiro por issue e encarece a leitura do painel.</summary>
  Task<IReadOnlyDictionary<string, JiraIssueHistory>> GetIssueHistoryAsync(
    string userId, string projectKey, IReadOnlyCollection<string> issueKeys,
    CancellationToken ct = default);

  /// <summary>Sprints do board para popular o filtro, da mais recente para a mais antiga.</summary>
  Task<IReadOnlyList<JiraSprintInfo>> GetSprintOptionsAsync(
    string userId, string projectKey, CancellationToken ct = default, IReadOnlyList<long>? boardIds = null);
}
