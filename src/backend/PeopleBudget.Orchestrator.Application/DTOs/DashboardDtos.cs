namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>
/// Agregacoes para a tela de Dashboard do Portal Admin. Formato espelha o
/// shape consumido pelos componentes do template (.ai/_shared/templates/portal-admin).
/// Pecas sem dados suficientes retornam vazias/zeradas (best-effort).
/// </summary>
public record DashboardMetricsDto(
  DateTime From,
  DateTime To,
  DashboardKpisDto Kpis,
  List<WorkflowCountDto> ByWorkflow,
  List<WorkflowCostDto> CostByWorkflow,
  List<AgentMetricDto> TopCostAgents,
  List<AgentMetricDto> TopSlowAgents,
  List<AgentMetricDto> AvgCostAgents,
  List<TimelinePointDto> ActivityTimeline,
  List<WorkflowTimeDto> TimePerWorkflow,
  DashboardExecutiveDto Executive);

public record DashboardKpisDto(
  int Running,
  int AvgProgress,
  decimal CostMonth,
  decimal PrevMonthCostUsd,
  long TokensMonth,
  int AvgTimeSeconds,
  int Completed,
  int Failed,
  int Cancelled);

public record WorkflowCountDto(string Label, int Count);

public record WorkflowCostDto(string Label, decimal Value);

public record AgentMetricDto(string AgentId, string Name, decimal Value);

public record TimelinePointDto(DateTime Day, int Count, decimal Cost);

/// <summary>
/// Atividades da semana corrente (seg-dom), dia a dia, com os valores
/// correspondentes da semana anterior para comparativo sobreposto.
/// </summary>
public record WeeklyActivityDto(
  DateTime CurrentWeekStart,
  DateTime PreviousWeekStart,
  List<WeekPointDto> Days);

/// <summary>
/// Paineis de Atividades do dashboard: concluidas por usuario (mes anterior x
/// corrente) e as ultimas atividades cadastradas com o status atual.
/// </summary>
public record ActivityDashboardDto(
  List<UserActivityCountDto> ByUser,
  List<RecentActivityDto> Recent);

public record UserActivityCountDto(
  string User,
  int PreviousMonth,
  int CurrentMonth,
  string? DisplayName = null,
  string? Email = null);

/// <summary>
/// Painel Operacional orientado ao TIME (squad do usuario logado). As atividades
/// (issues) sao escopadas ao projeto ativo e a(s) squad(s) do usuario. Substitui a
/// leitura de custo/tokens por indicadores de fluxo de entrega da equipe.
/// </summary>
public record TeamDashboardDto(
  DateTime From,
  DateTime To,
  TeamKpisDto Kpis,
  List<WorkflowCountDto> ByWorkflow,
  List<UserCompletedCountDto> CompletedByUser,
  WeeklyByUserDto WeeklyCompletedByUser);

/// <summary>KPIs de atividade do painel: contagens da squad (em andamento / em
/// testes = Aguardando aprovacao / concluidas no periodo) e concluidas do proprio
/// usuario no periodo. "Em andamento" e "em testes" sao snapshot (status atual);
/// as "concluidas" respeitam a janela [From, To].</summary>
public record TeamKpisDto(
  int TeamRunning,
  int TeamTesting,
  int TeamCompleted,
  int UserCompleted);

/// <summary>Issues concluidas por usuario da squad no periodo (grafico que
/// substitui "Custo por workflow"). Agrupado por CreatedBy.</summary>
public record UserCompletedCountDto(
  string UserId,
  int Count,
  string? DisplayName = null,
  string? Email = null);

/// <summary>Concluidas na semana corrente (seg-dom) por dia e por usuario. Cada
/// serie tem 7 contagens indexadas de segunda (0) a domingo (6); os rotulos do
/// eixo X sao aplicados no frontend.</summary>
public record WeeklyByUserDto(
  DateTime WeekStart,
  List<WeeklyUserSeriesDto> Series);

public record WeeklyUserSeriesDto(
  string UserId,
  string Label,
  List<int> Counts);

public record RecentActivityDto(
  string Code,
  string Title,
  string Status,
  DateTime CreatedAt,
  string CreatedBy);

public record WeekPointDto(
  string Label,
  DateTime Day,
  int Count,
  decimal Cost,
  int PrevCount,
  decimal PrevCost);

public record WorkflowTimeDto(string Label, int AvgSeconds, int StdSeconds);

public record DashboardExecutiveDto(
  decimal Roi,
  int Throughput,
  double LeadTimeHours,
  decimal CostPerIssue,
  List<SquadAdoptionDto> Adoption,
  RoiBreakdownDto RoiBreakdown);

public record SquadAdoptionDto(string Squad, int Count, int Pct);

/// <summary>Composicao detalhada do ROI para o painel "ROI - composicao".
///
/// Conceito: toda hora que a IA opera tem 1h de humano supervisionando
/// (alguem precisa instruir, revisar e aprovar). O custo real do uso de IA
/// e portanto a soma do custo de tokens LLM com o custo humano de supervisao.
///
/// Semantica:
///  - HoursEstimated         : SUM(ManualHoursPerWorkflow[wf]) das execucoes Completed.
///                             "Se tivessemos feito manual quanto custaria em horas."
///  - HoursAiSpent           : SUM(duracao real) das execucoes Completed (em horas).
///                             "Tempo real que a IA gastou" — tambem o tempo que o
///                             humano gastou supervisionando (regra 1:1).
///  - HoursSaved             : HoursEstimated - HoursAiSpent. Liquido em horas.
///  - HourCostUsd            : Custo-hora do dev (RoiSettings.HourlyRateUsd).
///  - HumanCostUsd           : HoursEstimated * HourCostUsd. Custo que SERIA gasto manual.
///  - AiCostUsd              : SUM(TotalCostUsd) das execucoes (tokens LLM).
///  - HumanSupervisionCostUsd: HoursAiSpent * HourCostUsd. Custo do humano que
///                             supervisiona a IA durante a operacao.
///  - TotalAiCostUsd         : AiCostUsd + HumanSupervisionCostUsd. Custo TOTAL
///                             de operar com IA (LLM + supervisao humana).
///  - NetRoiUsd              : HumanCostUsd - TotalAiCostUsd. ROI liquido em USD.
/// </summary>
public record RoiBreakdownDto(
  decimal HoursEstimated,
  decimal HoursAiSpent,
  decimal HoursSaved,
  decimal HourCostUsd,
  decimal HumanCostUsd,
  decimal AiCostUsd,
  decimal HumanSupervisionCostUsd,
  decimal TotalAiCostUsd,
  decimal NetRoiUsd);

/// <summary>
/// Grafico "Tempo de desenvolvimento" do Painel Workflow: as ultimas execucoes do escopo
/// do painel (projeto ativo + squad), independente do status, cada uma com o tempo dos
/// agentes e o tempo dos hooks. As regras de calculo estao em
/// <c>Services.ExecutionTimeCalculator</c>; os dois tempos se sobrepoem e nao se somam.
/// </summary>
public record DevelopmentTimeDto(List<DevelopmentTimeItemDto> Items);

/// <param name="Issue">Rotulo da ISSUE ("CHAVE · Titulo", ou so a chave, ou o inicio do id).</param>
/// <param name="AgentMs">Tempo decorrido pelos agentes (uniao dos intervalos dos stepRuns).</param>
/// <param name="HookMs">Soma de <c>DurationMs</c> dos hook_events da execucao.</param>
public record DevelopmentTimeItemDto(
  string ExecutionId,
  string Issue,
  string? IssueKey,
  string? IssueTitle,
  string? WorkflowName,
  string Status,
  DateTime StartedAt,
  long AgentMs,
  long HookMs,
  int HookCount);

/// <summary>
/// Drawer "Visualizar" da tabela "Atividades em andamento": identificacao da ISSUE, janela
/// da execucao, quem disparou (e a squad dessa pessoa) e o uso de hooks agrupado por nome.
/// <c>CompletedAt</c> nulo = execucao ainda em andamento.
/// </summary>
public record DashboardExecutionDetailDto(
  string ExecutionId,
  string? ActivityId,
  string Issue,
  string? IssueKey,
  string? IssueTitle,
  string? WorkflowName,
  string Status,
  DateTime StartedAt,
  DateTime? CompletedAt,
  string? UserId,
  string? UserName,
  string? Squad,
  long AgentMs,
  long HookTotalMs,
  int HookTotalCount,
  List<ExecutionHookUsageDto> Hooks,
  /// <summary>Tokens somados das etapas (MAF ou CLI externa via usage_tracker).</summary>
  int TotalTokens = 0,
  /// <summary>Custo somado das etapas, em USD.</summary>
  decimal TotalCostUsd = 0,
  /// <summary>False quando nenhuma etapa informou custo: a tela mostra "n/r", nao US$ 0.</summary>
  bool CostReported = false,
  /// <summary>Etapas registradas (stepRuns) da execucao.</summary>
  int StepCount = 0,
  /// <summary>Etapas com tokens estimados por tamanho de texto (a tela mostra "~").</summary>
  int TokensEstimatedSteps = 0,
  /// <summary>Etapas cuja ferramenta nao expoe consumo (a tela mostra "parcial" / "nao medido").</summary>
  int TokensNotMeasuredSteps = 0);

/// <summary>Uso de um hook numa execucao: quantas vezes disparou e o tempo somado.</summary>
public record ExecutionHookUsageDto(string HookName, int Count, long TotalMs);
