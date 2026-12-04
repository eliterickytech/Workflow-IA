using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

public interface IJiraIssueReader
{
  Task<JiraIssueContext?> GetIssueAsync(string userId, string issueKey, CancellationToken ct = default);

  /// <summary>Sprint de cada issue em UMA busca (jql `key in (...)`). Chaves
  /// inexistentes sao ignoradas; dicionario vazio em qualquer falha.</summary>
  Task<IReadOnlyDictionary<string, JiraIssueSprint>> GetSprintsAsync(
    string userId, IReadOnlyCollection<string> issueKeys, CancellationToken ct = default);
}
