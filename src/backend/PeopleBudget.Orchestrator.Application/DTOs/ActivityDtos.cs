namespace PeopleBudget.Orchestrator.Application.DTOs;

public record ExecuteActivityRequest(
  string? Context = null,
  List<string>? Projects = null,
  string? UserId = null,
  string? LlmProviderId = null,
  string? ExecutionRouteMode = null,
  string? ExecutionChannel = null,
  Guid? RequestId = null);

public record ActivityDto(
  string Id,
  string Code,
  string Title,
  string Description,
  string Sprint,
  string WorkflowId,
  string? WorkflowName,
  string ProjectId,
  string? ProjectName,
  List<string> SubProjectIds,
  List<string>? SubProjectNames,
  bool IsActive,
  DateTime CreatedAt,
  string CreatedBy,
  DateTime? UpdatedAt,
  string? UpdatedBy,
  string? LastExecutionId,
  /// <summary>Nome do enum do status (ex.: "Completed"), resolvido a partir de
  /// <see cref="LastExecutionStatusId"/> via ExecutionStatusCatalog. Mantido para
  /// a UI (statusLabel/asStatus) que mapeia o nome do enum para rotulo/cor.</summary>
  string? LastExecutionStatus,
  /// <summary>FK -> execution_statuses._id (Guid em string). Source-of-truth do
  /// status persistido na collection activities (lastExecutionStatusId, CSUUID).</summary>
  string? LastExecutionStatusId,
  DateTime? LastExecutionStartedAt,
  DateTime? LastExecutionCompletedAt,
  string? LastExecutedBy,
  int? StepsDone = null,
  int? StepsTotal = null,
  /// <summary>Estimativa cru (story point). Interpretacao (pontos/horas/dias)
  /// vem da <see cref="EstimationRuleDto"/>.</summary>
  decimal Estimate = 0,
  /// <summary>FK -> users._id (CSUUID em string). Usuario responsavel da atividade.</summary>
  string? UserId = null,
  /// <summary>FK -> squads._id (CSUUID em string). Equipe (squad) dona da atividade.</summary>
  string? SquadId = null,
  /// <summary>Aviso de catalogos fora de sincronia no momento da criacao (RIC-63).
  /// Null quando sincronizado; a UI mostra o aviso sem impedir a criacao.</summary>
  string? CatalogSyncWarning = null,
  /// <summary>Nome de quem executa a atividade: quem rodou a ultima execucao; sem execucao,
  /// o responsavel; sem responsavel, quem cadastrou. Preenchido pela listagem.</summary>
  string? ExecutorName = null,
  /// <summary>Tokens somados de TODAS as execucoes da atividade, do Portal e do harness.</summary>
  long TotalTokens = 0,
  /// <summary>Custo somado de todas as execucoes da atividade.</summary>
  decimal TotalCostUsd = 0,
  /// <summary>Execucoes somadas; zero = atividade sem execucao.</summary>
  int ExecutionCount = 0,
  /// <summary>Falso quando alguma etapa nao teve custo informado pela ferramenta: o custo e um piso.</summary>
  bool CostReported = true,
  /// <summary>Etapas cuja ferramenta nao expoe consumo: os tokens delas sao desconhecidos, nao zero.</summary>
  int TokensNotMeasuredSteps = 0,
  /// <summary>Etapas com tokens estimados por tamanho de texto.</summary>
  int TokensEstimatedSteps = 0);

/// <summary>KPIs da tela de atividades. Contagens sobre TODO o conjunto que casa
/// com os filtros (busca/projeto/escopo), independentes da paginacao — por isso
/// vivem num endpoint proprio (GET /api/activities/summary) e nao sao derivadas
/// da pagina corrente.</summary>
public record ActivitiesSummaryDto(
  int Total,
  int Pending,
  int Running,
  int Completed,
  int Failed,
  int Inactive);

/// <summary>Body para POST /api/activities. ProjectId obrigatorio, SubProjectIds
/// opcional (Architect declara depois via PUT /sub-projects).</summary>
public record CreateActivityRequest(
  string Code,
  string Title,
  string Description,
  string Sprint,
  string WorkflowId,
  string ProjectId,
  decimal Estimate,
  List<string>? SubProjectIds = null);

/// <summary>Body para PUT /api/activities/{id}/sub-projects. Architect atualiza
/// quando IMPACTO for declarado.</summary>
public record UpdateActivitySubProjectsRequest(
  List<string> SubProjectIds);

/// <summary>Body para PUT /api/activities/{id} (metadata basica).</summary>
public record UpdateActivityRequest(
  string? Title = null,
  string? Description = null,
  string? Sprint = null,
  decimal? Estimate = null);
