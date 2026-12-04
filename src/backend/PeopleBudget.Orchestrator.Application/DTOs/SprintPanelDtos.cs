namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Buckets de fluxo do painel. Nomes estaveis: o mapa de status por projeto
/// (project_settings.sprintPanel.statusMap) referencia estas chaves.</summary>
public static class SprintPanelBuckets
{
  public const string Todo = "todo";
  public const string Development = "development";
  public const string CodeReview = "codeReview";
  public const string Testing = "testing";
  public const string Done = "done";
  public const string Excluded = "excluded";

  /// <summary>Buckets que compoem "Em andamento" na leitura do painel.</summary>
  public static readonly string[] InProgress = [Development, CodeReview, Testing];

  /// <summary>Ordem de exibicao. <see cref="Excluded"/> fica fora: cancelado nao entra
  /// no fluxo nem no denominador do ritmo.</summary>
  public static readonly string[] DisplayOrder = [Todo, Development, CodeReview, Testing, Done];
}

/// <summary>Modo de filtro do painel. Sprint nomeada ou intervalo de datas.</summary>
public enum ESprintPanelFilterMode
{
  CurrentSprint = 0,
  NamedSprint = 1,
  DateRange = 2,
}

/// <summary>Periodo coberto pela consulta, ja resolvido pelo handler.</summary>
/// <param name="SprintName">Nome da sprint quando o filtro for por sprint.</param>
/// <param name="StartDate">Inicio efetivo do periodo.</param>
/// <param name="EndDate">Fim efetivo do periodo.</param>
/// <param name="BusinessDaysTotal">Dias uteis do periodo.</param>
/// <param name="BusinessDaysElapsed">Dias uteis ja decorridos, limitado ao total.</param>
public sealed record SprintPanelPeriodDto(
  string? SprintName,
  DateOnly? StartDate,
  DateOnly? EndDate,
  int BusinessDaysTotal,
  int BusinessDaysElapsed);

/// <summary>Contagem e pontuacao de um recorte qualquer.</summary>
/// <summary>Contagem e esforco de um recorte. O esforco vem do campo de story points do
/// Jira, onde o time grava DIAS — 0,5 e meio dia. O nome "pontos" fica so na fronteira de
/// integracao, que e onde ele descreve a realidade.</summary>
public sealed record SprintPanelTallyDto(int IssueCount, decimal EstimatedDays);

/// <summary>Um bucket do fluxo, com os status do board que caem nele.</summary>
public sealed record SprintPanelBucketDto(
  string Bucket,
  string Label,
  SprintPanelTallyDto Tally,
  IReadOnlyList<string> Statuses);

/// <summary>Leitura do velocimetro. O ponteiro segue <see cref="CompletedPercent"/>
/// e a marca de referencia segue <see cref="ElapsedPercent"/>.</summary>
/// <param name="Metric">"issues" ou "points" — a base do indicador principal.</param>
/// <param name="CompletedPercent">Percentual concluido na metrica principal.</param>
/// <param name="ElapsedPercent">Percentual de dias uteis ja decorridos.</param>
/// <param name="DeltaPercentagePoints">CompletedPercent menos ElapsedPercent.</param>
/// <param name="Health">"onTrack", "attention" ou "late".</param>
/// <param name="CompletedPercentByDays">Mesma leitura por dias estimados, sempre presente
/// para exibicao secundaria.</param>
public sealed record SprintPanelPaceDto(
  string Metric,
  decimal CompletedPercent,
  decimal ElapsedPercent,
  decimal DeltaPercentagePoints,
  string Health,
  decimal CompletedPercentByDays);

/// <summary>Cobertura de estimativa. Quando <see cref="IssuesWithoutEstimate"/> for
/// alto, a leitura por pontos deixa de representar o escopo e a tela avisa.</summary>
public sealed record SprintPanelCoverageDto(
  int IssuesTotal,
  int IssuesWithoutEstimate,
  decimal EstimatedPercent,
  int SubTasksExcluded);

/// <summary>Issue de retrabalho (tipo Manutencao) e a origem vinculada, quando houver.</summary>
public sealed record SprintPanelReworkDto(
  string Key,
  string Summary,
  string Status,
  string Bucket,
  string? AssigneeName,
  decimal EstimatedDays,
  string? OriginKey,
  string? OriginLinkType,
  string? QaName = null,
  DateTimeOffset? ReportedAt = null,
  string? Url = null,
  string? OriginUrl = null);

/// <summary>O que o changelog conta sobre uma issue, no formato da tabela. Chega numa
/// chamada separada porque o changelog e caro.</summary>
/// <param name="DaysInStatus">Dias corridos desde a ultima mudanca de status.</param>
public sealed record SprintPanelIssueHistoryDto(
  string? PreviousAssignee,
  int? DaysInStatus);

/// <summary>Issue da sprint como a tabela do painel exibe. O desenvolvedor vem do campo
/// "Desenvolvedor" da issue; quando ele esta vazio, a tela completa pelo changelog do Jira,
/// que é caro de trazer junto — sai numa chamada separada e sob demanda.</summary>
/// <param name="Url">Link direto para a issue no Jira. Null quando o host nao veio.</param>
/// <param name="AddedAfterSprintStart">Verdadeiro quando a issue foi criada depois que a
/// sprint ja tinha comecado: escopo que entrou a mais, nao planejado. Null quando a sprint
/// nao tem data de inicio ou a issue nao tem data de criacao.</param>
/// <param name="DeveloperName">Campo "Desenvolvedor" da issue no Jira. Null quando vazio.</param>
public sealed record SprintPanelIssueDto(
  string Key,
  string? Url,
  string Summary,
  string Status,
  string Bucket,
  string? AssigneeName,
  decimal EstimatedDays,
  bool? AddedAfterSprintStart,
  PeopleBudget.Orchestrator.Application.Models.Integrations.JiraDevelopmentEvidence? DevelopmentEvidence = null,
  string? DeveloperName = null);

/// <summary>Resposta do painel. Tudo ja agregado: a tela nao recalcula nada.</summary>
/// <param name="UnmappedStatuses">Status do board fora do mapa configurado. A tela
/// exibe como aviso — silenciar faria o total divergir do Jira.</param>
public sealed record SprintPanelDto(
  SprintPanelPeriodDto Period,
  SprintPanelTallyDto Committed,
  IReadOnlyList<SprintPanelBucketDto> Buckets,
  SprintPanelTallyDto InProgress,
  SprintPanelPaceDto Pace,
  SprintPanelCoverageDto Coverage,
  IReadOnlyList<SprintPanelReworkDto> Rework,
  SprintPanelTallyDto ReworkTally,
  IReadOnlyList<SprintPanelIssueDto> Issues,
  IReadOnlyList<string> UnmappedStatuses,
  DateTime FetchedAt);

/// <summary>Time do combobox do cabecalho: chave enviada na consulta e rotulo exibido.</summary>
public sealed record SprintPanelTeamDto(string Key, string Name);

/// <summary>Sprint disponivel no filtro.</summary>
public sealed record SprintPanelSprintOptionDto(
  long? Id,
  string Name,
  string? State,
  DateOnly? StartDate,
  DateOnly? EndDate);
