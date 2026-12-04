using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
namespace PeopleBudget.Orchestrator.Application.Models.Integrations;

/// <summary>Comentario de uma ISSUE. <c>Id</c> permite editar o comentario no lugar.</summary>
public sealed record JiraCommentItem(string Author, string Body, DateTime? CreatedAt, string? Id = null);

public sealed record JiraIssueContext(
  string Key,
  string Summary,
  string? IssueType,
  string? Status,
  string? Description,
  IReadOnlyList<JiraCommentItem> Comments);

/// <summary>
/// Le uma ISSUE do Jira usando o TRACKER CONFIGURADO DO USUARIO (host + PAT
/// decifrado das settings do wizard). Usado pelo gatilho /ISSUE do Spec
/// Assistant. Null = sem configuracao, issue inexistente ou erro (o chamador
/// degrada com mensagem amigavel).
/// </summary>
/// <summary>Sprint corrente de uma issue (campo greenhopper do Jira Server/DC).
/// State: ACTIVE | CLOSED | FUTURE.</summary>
public sealed record JiraIssueSprint(string Key, long? SprintId, string? SprintName, string? SprintState);
