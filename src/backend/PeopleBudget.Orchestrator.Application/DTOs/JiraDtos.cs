namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Resumo de uma issue do Jira para autopreenchimento da Atividade
/// (titulo = summary, contexto = description, sprint = campo de sprint do
/// board, story points = estimativa cru). O significado do story point
/// (pontos/horas/dias) e definido pela <see cref="EstimationRuleDto"/>.
///
/// <para><see cref="Url"/> e o link <c>{host}/browse/{key}</c> montado com o host do cadastro do
/// usuario: as skills de PR e de relatorio usam esse link em vez de ler <c>JIRA_HOST</c> do
/// ambiente.</para></summary>
public record JiraIssueDto(
  string Key,
  string Summary,
  string? Description,
  string? Sprint,
  string? Status,
  decimal? StoryPoints = null,
  string? Url = null,
  string? IssueType = null,
  string? Assignee = null,
  string? Priority = null,
  IReadOnlyList<string>? Labels = null,
  IReadOnlyList<JiraIssueCommentDto>? Comments = null,
  IReadOnlyList<JiraAttachmentDto>? Attachments = null);

/// <summary>Anexo de uma issue (metadados de <c>fields.attachment</c>). O conteudo se baixa com
/// <c>jira_download_attachments</c>.</summary>
public record JiraAttachmentDto(
  string Id,
  string FileName,
  string? MimeType,
  long Size,
  string? Created,
  string? Author);

/// <summary>Conteudo baixado de um anexo.</summary>
public record JiraAttachmentContent(JiraAttachmentDto Attachment, byte[] Content);

/// <summary>Comentario existente de uma issue, como vem em <c>fields.comment.comments</c>.
/// <c>Updated</c> e a ultima edicao: o gate de entrega aceita comentario editado depois do PR.</summary>
public record JiraIssueCommentDto(
  string Id,
  string? Author,
  string? Created,
  string Body,
  string? Updated = null);

/// <summary>Item enxuto do resultado de uma busca JQL (RIC-190): usado pela tool
/// jira_search_issues do MCP proprio.</summary>
public record JiraIssueSearchItemDto(
  string Key,
  string Summary,
  string? Status,
  string? IssueType = null,
  string? Assignee = null,
  string? Updated = null,
  string? Url = null);

/// <summary>Comentario criado em uma issue do Jira (RIC-190): eco do POST
/// /rest/api/2/issue/{key}/comment.</summary>
public record JiraCommentDto(
  string Id,
  string? Created);

/// <summary>Usuario dono da credencial, como o Jira o ve (<c>/rest/api/2/myself</c>).</summary>
public record JiraUserDto(
  string Name,
  string DisplayName,
  string? Email);

/// <summary>Apontamento de horas de uma issue.</summary>
public record JiraWorklogDto(
  string Id,
  string? Author,
  string? AuthorDisplayName,
  string? Started,
  int TimeSpentSeconds,
  string? Comment);

/// <summary>Transicao de status disponivel para a issue no momento.</summary>
public record JiraTransitionDto(
  string Id,
  string Name,
  string? To);

/// <summary>Issue criada: chave e link.</summary>
public record JiraCreatedIssueDto(
  string Key,
  string Url);

/// <summary>Relatorio semanal do usuario ja renderizado no <c>template.md</c> da skill, com o nome
/// de arquivo sugerido e os totais para o resumo no chat.</summary>
public record JiraWeeklyReportDto(
  string Markdown,
  string FileName,
  string User,
  string DisplayName,
  string PeriodStart,
  string PeriodEnd,
  int Activities,
  string TotalTime,
  int InProgress,
  int Impediments);
