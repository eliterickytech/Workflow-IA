using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
namespace PeopleBudget.Orchestrator.Application.Models.Integrations;

/// <summary>Uma entrega normalizada. No escopo pessoal pode ser uma atividade
/// de Dataload migrada para subtask; o pai nao duplica essa entrega.</summary>
/// <param name="StoryPoints">Pontos da issue. Ausencia de estimativa vira 0 por
/// decisao de produto, e a contagem de ausentes viaja em
/// <see cref="JiraSprintSnapshot.IssuesWithoutEstimate"/>.</param>
/// <param name="HasEstimate">Falso quando o campo de story points veio nulo.</param>
/// <param name="Links">Vinculos da issue, usados para achar a origem do retrabalho.</param>
/// <param name="DeveloperName">Campo customizado "Desenvolvedor" da issue no Jira (bloco People).
/// Null quando o campo nao existe no Jira ou esta vazio na issue.</param>
public sealed record JiraBoardIssue(
  string Key,
  string Summary,
  string IssueType,
  string Status,
  string? StatusCategory,
  decimal StoryPoints,
  bool HasEstimate,
  string? AssigneeName,
  DateTime? StatusChangedAt,
  IReadOnlyList<string> Labels,
  IReadOnlyList<JiraIssueLink> Links,
  DateTime? CreatedAt = null,
  JiraDevelopmentEvidence? DevelopmentEvidence = null,
  string? DeveloperName = null);

public sealed record JiraDevelopmentEvidence(string SourceKey, DateTimeOffset CompletedAt, string Reason);

public sealed record JiraReworkEvidence(
  JiraBoardIssue Maintenance,
  string OriginKey,
  string OriginLinkType,
  string QaName,
  DateTimeOffset ReportedAt);

/// <summary>Vinculo entre issues. <paramref name="Direction"/> e "outward" ou "inward".</summary>
public sealed record JiraIssueLink(string TypeName, string Direction, string TargetKey);

/// <summary>Sprint do board, com as datas que o painel usa para medir tempo decorrido.</summary>
public sealed record JiraSprintInfo(
  long? Id,
  string Name,
  string? State,
  DateOnly? StartDate,
  DateOnly? EndDate);

/// <summary>
/// O que o changelog do Jira conta sobre uma issue. Os dois dados saem da MESMA leitura
/// porque o changelog vem inteiro de qualquer jeito — pedir duas vezes seria pagar dobrado.
/// </summary>
/// <param name="StatusChangedAt">Quando o status mudou pela ultima vez. Vem do changelog
/// porque o campo <c>statuscategorychangedate</c> so existe no Jira Cloud — no Server ele
/// nao e devolvido, e a data ficava sempre nula.</param>
/// <param name="PreviousAssignee">Quem estava com a issue imediatamente antes do
/// responsavel atual. Null quando a issue nunca trocou de maos.</param>
public sealed record JiraIssueHistory(
  string? PreviousAssignee,
  DateTime? StatusChangedAt);

/// <summary>Retorno da leitura do board.</summary>
/// <param name="Truncated">Verdadeiro quando o teto de paginacao foi atingido. A tela
/// avisa: truncar em silencio faz o painel mentir sem sinal nenhum.</param>
public sealed record JiraSprintSnapshot(
  JiraSprintInfo? Sprint,
  IReadOnlyList<JiraBoardIssue> Issues,
  int SubTasksExcluded,
  int IssuesWithoutEstimate,
  bool Truncated,
  string? Host = null,
  IReadOnlyList<JiraReworkEvidence>? VerifiedRework = null);

/// <summary>Filtro da consulta. Sprint corrente, sprint nomeada ou intervalo de datas.</summary>
/// <param name="BoardIds">Boards do time escolhido no cabecalho. Com boards, as issues saem do
/// filtro de cada board e as sprints sao as deles; sem boards vale o projeto.</param>
public sealed record JiraSprintQuery(
  string ProjectKey,
  string? SprintName = null,
  DateOnly? StartDate = null,
  DateOnly? EndDate = null,
  bool OnlyMine = false,
  IReadOnlyList<long>? BoardIds = null);

/// <summary>Erro de leitura do tracker, distinguindo o que a tela precisa tratar
/// de forma diferente (credencial invalida manda o usuario para o login).</summary>
public enum EJiraSprintReadError
{
  None = 0,
  NotConfigured = 1,
  Unauthorized = 2,
  RequestFailed = 3,
}

/// <summary>Resultado da leitura: snapshot OU erro tipado, nunca excecao para
/// fluxo esperado.</summary>
public sealed record JiraSprintReadResult(
  JiraSprintSnapshot? Snapshot,
  EJiraSprintReadError Error,
  string? Message)
{
  public static JiraSprintReadResult Ok(JiraSprintSnapshot snapshot) =>
    new(snapshot, EJiraSprintReadError.None, null);

  public static JiraSprintReadResult Fail(EJiraSprintReadError error, string message) =>
    new(null, error, message);
}
