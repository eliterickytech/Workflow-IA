using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.DTOs;

public record ExecutionDto(
  string Id,
  string WorkflowId,
  string? Sprint,
  string? Activity,
  string Status,
  string Context,
  List<string> Projects,
  ExecutionWorkspaceDto? Workspace,
  List<ExecutionStepDto> Steps,
  List<ExecutionActionDto> Actions,
  List<ExecutionArtifactDto> Artifacts,
  int TotalTokens,
  decimal TotalCostUsd,
  DateTime StartedAt,
  DateTime? CompletedAt,
  string Duration,
  string? ActivityId = null,
  string? ActivityName = null,
  string? WorkflowName = null,
  string? FinalVerdict = null,
  List<ExecutionStepRunDto>? StepRuns = null,
  string? StatusId = null,
  string? StatusName = null,
  string? ProjectId = null,
  string? ProjectName = null,
  /// <summary>Plano do workflow fotografado no registro: esqueleto da timeline
  /// (1 card por step) disponivel antes de existir qualquer stepRun.</summary>
  List<ExecutionPlannedStepDto>? PlannedSteps = null,
  /// <summary>Mensagem do erro quando Status=Failed (vinda de Fail()).
  /// Critico expor pra UI mostrar o motivo ao operador.</summary>
  string? FailureReason = null,
  /// <summary>Feedback registrado quando o operador aprovou/rejeitou um gate.
  /// Tambem usado por AwaitApproval() pra explicar por que parou.</summary>
  string? ApprovalFeedback = null,
  /// <summary>Aguardando vaga na fila do worker: enfileirada e ainda sem dono.
  /// A UI a distingue de "em andamento" para nao parecer travada (RIC-119, RF-11).</summary>
  bool IsQueued = false,
  /// <summary>Arestas do grafo percorridas nesta execucao (RIC-131). Casa
  /// FromStepId/ToStepId com PlannedSteps[].StepId para destacar o caminho.</summary>
  List<ExecutionLoopIterationDto>? LoopIterations = null,
  /// <summary>ISSUE da atividade (RIC-132, F-03): derivada de ActivityName. Sem
  /// isso o cabecalho da tela caia sempre no fallback id.slice(0,8).</summary>
  string? Issue = null,
  /// <summary>Anomalias do fluxo detectadas durante a conducao (RIC-227). Nao sao
  /// falhas — a execucao segue — mas precisam estar na tela ANTES de o operador
  /// aprovar o proximo gate.</summary>
  List<ExecutionHealthWarningDto>? HealthWarnings = null,
  bool HumanHandoffsRequired = false,
  bool HumanFinalApproval = false,
  int? PendingHumanHandoffStepOrder = null,
  List<ExecutionTechnicalAdvisoryDto>? TechnicalAdvisories = null);

public record ExecutionTechnicalAdvisoryDto(int StepOrder, Guid StepRunId, string Message, DateTime CreatedAt, string? ItemId);

/// <summary>Anomalia de fluxo exibida ao operador (RIC-227).</summary>
public record ExecutionHealthWarningDto(
  string Code,
  string Target,
  string Message,
  DateTime DetectedAt);

/// <summary>Step planejado (snapshot do workflow, RIC-131). Order inteira e
/// consecutiva. Carrega a topologia (StepId + rotas + arestas) para a tela
/// desenhar o grafo executado.</summary>
public record ExecutionPlannedStepDto(
  int Order,
  string AgentName,
  bool RequiresApproval,
  string? StepType,
  string? StepId = null,
  string? ConditionalField = null,
  string? NextStepIdOnFailure = null,
  string? JoinPolicy = null,
  List<ExecutionPlannedRouteDto>? Routes = null);

/// <summary>Rota de saida fotografada no plano (RIC-131). Espelha
/// WorkflowStepRouteDto; alvo por StepId do snapshot.</summary>
public record ExecutionPlannedRouteDto(
  string? Field,
  string Operator,
  string? Value,
  string TargetStepId,
  bool IsDefault,
  string? Verdict,
  int MaxIterations);

/// <summary>Contador de travessia por aresta (RIC-131). Count &gt; 1 numa aresta
/// de retorno = loop; o painel de iteracoes usa isso.</summary>
public record ExecutionLoopIterationDto(
  string? FromStepId,
  string ToStepId,
  int Count);

/// <summary>
/// Projecao enxuta de uma execucao para listagens e para a tabela "ao vivo"
/// do dashboard. Evita trafegar steps/actions/artifacts completos.
/// </summary>
public record ExecutionSummaryDto(
  string Id,
  string? ActivityId,
  string? ActivityName,
  string? WorkflowName,
  string Status,
  DateTime StartedAt,
  DateTime? CompletedAt,
  string Duration,
  string? CurrentStepAgentId,
  int? CurrentStepOrder,
  int StepsDone,
  int StepsTotal,
  int TotalTokens,
  decimal TotalCostUsd,
  string? OwnerUserId,
  string? StatusId = null,
  string? StatusName = null,
  string? ProjectId = null,
  string? ProjectName = null,
  /// <summary>Aguardando vaga na fila do worker (RIC-119, RF-11): distingue enfileirada
  /// de em andamento nas listagens, para nao parecer parada sem explicacao.</summary>
  bool IsQueued = false,
  /// <summary>Chave da ISSUE (ex.: <c>DRHOPERACAO-691</c>), extraida de <c>ActivityName</c>.</summary>
  string? Issue = null,
  /// <summary>Titulo da ISSUE, extraido de <c>ActivityName</c> ("CHAVE - Titulo").</summary>
  string? IssueTitle = null,
  /// <summary>Nome de quem disparou a execucao. Preenchido pela listagem
  /// (<c>GET /api/executions</c>); o evento de tempo real nao resolve pessoa e manda nulo.</summary>
  string? OwnerName = null,
  /// <summary>Squad(s) do dono no projeto da execucao. Mesma regra de <see cref="OwnerName"/>.</summary>
  string? OwnerSquad = null);

/// <summary>Andamento de um step. <c>IsSkipped</c> (RIC-227) marca etapa que o fluxo nao
/// percorreu porque uma rota o levou por outro caminho — nem concluida, nem falha.</summary>
public record ExecutionStepRunDto(
  string Id,
  string? AgentId,
  string AgentName,
  int StepOrder,
  DateTime StartedAt,
  DateTime? EndedAt,
  int? DurationSeconds,
  int Retries,
  string? OutputSummary,
  string? LastRetryReason,
  int TokensUsed = 0,
  decimal CostUsd = 0,
  string? SubProjectId = null,
  string? SubProjectName = null,
  /// <summary>Cli / Maf / Chat. Null para registros antigos.</summary>
  string? ExecutionMode = null,
  /// <summary>Falha do step (RIC-132, F-01): true quando este step estava aberto
  /// no momento em que a execucao falhou. A timeline usa isso para pintar falha
  /// em vez de "Concluida".</summary>
  bool Failed = false,
  /// <summary>Etapa que o fluxo nao percorreu por causa de uma rota (RIC-227).
  /// O motivo do desvio vem em <c>OutputSummary</c>.</summary>
  bool IsSkipped = false,
  /// <summary>Turno dentro de um step de mesa redonda (RIC-254). Null nos steps comuns.
  /// A timeline agrupa por <c>StepOrder</c> e ordena os turnos por este campo.</summary>
  int? TurnIndex = null,
  /// <summary>Voltas de conversa gastas na etapa (RIC-257). Distingue uma volta cara de
  /// noventa baratas, que exigem consertos opostos. Null quando o provedor nao informa.</summary>
  int? Turns = null,
  /// <summary>Tempo de API da etapa em milissegundos (RIC-257). Separa espera de provedor de
  /// espera humana. Null quando o provedor nao informa.</summary>
  long? ApiDurationMs = null,
  /// <summary>Se o custo veio da ferramenta (RIC-271). False: custo nao reportado, gravado como
  /// zero. Null: registro antigo ou vindo da API de tracking, origem desconhecida.</summary>
  bool? CostReported = null,
  /// <summary>Tokens estimados por tamanho de texto, nao medidos: a UI mostra "~".</summary>
  bool TokensEstimated = false,
  /// <summary>A ferramenta nao expoe consumo: <c>TokensUsed</c> e desconhecido, a UI mostra "nao medido".</summary>
  bool TokensNotMeasured = false,
  /// <summary>Fonte do consumo (ex.: codex-rollout, api:openai, estimativa). Null em registro antigo.</summary>
  string? UsageSource = null,
  /// <summary>Entrada nao cacheada; null quando a fonte nao separa.</summary>
  long? InputTokens = null,
  /// <summary>Saida (inclui raciocinio); null quando a fonte nao separa.</summary>
  long? OutputTokens = null,
  /// <summary>Lidos do cache; null quando a fonte nao separa.</summary>
  long? CacheReadTokens = null,
  /// <summary>Gravados no cache; null quando a fonte nao separa.</summary>
  long? CacheWriteTokens = null);

public record ExecutionStepDto(
  string StepId,
  string AgentId,
  string AgentName,
  int StepOrder,
  int TokensUsed,
  decimal CostUsd,
  string Output,
  DateTime CompletedAt,
  /// <summary>Veredito emitido pelo step (RIC-127): None/Delivered/Adjust/Blocked.</summary>
  string? Verdict = null,
  /// <summary>Campos estruturados que o step emitiu (RIC-124/125), base do
  /// roteamento. Chave -> lista de valores.</summary>
  Dictionary<string, List<string>>? Fields = null,
  /// <summary>Feedback recebido na entrada (motivo da aresta de retorno/falha).</summary>
  string? Feedback = null,
  /// <summary>O que aconteceu no step (RIC-227): AgentRun / RoutingDecision /
  /// Convergence. A tela precisa distinguir trabalho de agente de passagem
  /// estrutural do grafo — sem isso, um no que so decidiu a rota aparecia na
  /// timeline como se tivesse entregue o trabalho do step anterior.</summary>
  string Kind = nameof(Domain.Enums.EStepExecutionKind.AgentRun),
  /// <summary>Falso quando nenhum agente foi executado neste step.</summary>
  bool RanAgent = true);

public record ExecutionWorkspaceDto(
  string RootPath,
  string SourceRepositoryPath,
  string RepositoryPath,
  string WorkingBranch,
  string ArtifactsPath,
  string LogsPath,
  Guid? SubProjectId = null,
  string? SubProjectName = null);

public record ExecutionActionDto(
  string ActionId,
  string ActionType,
  string Target,
  string Status,
  string? Output,
  string? Error,
  DateTime StartedAt,
  DateTime CompletedAt);

public record ExecutionArtifactDto(
  string ArtifactId,
  string Name,
  string Path,
  string ArtifactType,
  DateTime CreatedAt);

public record StartExecutionRequest(
  string? ActivityId = null,
  DateTime? StartedAt = null,
  string? WorkflowId = null,
  string? Sprint = null,
  string? Activity = null,
  List<string>? Projects = null,
  string Context = "",
  string? UserId = null,
  string? LlmProviderId = null,
  string? ExecutionRouteMode = null);

/// <summary>Atribui (ou limpa) o sub-projeto de um stepRun. Use null/empty
/// para limpar. SubProjectName e resolvido por lookup case-insensitive.</summary>
public record SetStepRunSubProjectRequest(
  string? SubProjectName);

/// <summary>Atualiza o projeto pai da execucao via nome.
/// O handler resolve ProjectName -> ProjectId via IProjectRepository.GetByNameAsync.</summary>
public record SetExecutionProjectRequest(
  string ProjectName);

/// <summary>Conclusao da execucao. <paramref name="ForceClose"/> ignora o checklist obrigatorio pendente;
/// so o <c>--force-close</c> do <c>ma-hooks track_activity end-activity</c> envia, com o motivo no veredito.</summary>
public record CompleteExecutionRequest(
  DateTime? EndedAt = null,
  int? DurationSeconds = null,
  string? FinalVerdict = null,
  bool ForceClose = false);

public record FailExecutionRequest(
  string Reason,
  DateTime? EndedAt = null,
  int? DurationSeconds = null,
  string? FinalVerdict = null);

/// <summary>Pedido de parada de uma execucao em andamento (RIC-227, Frente 6). O motivo e
/// opcional na borda e recebe um padrao — exigir texto para poder parar algo que ja se sabe
/// errado seria atrito na hora errada.</summary>
public record CancelExecutionRequest(string? Reason = null);

/// <summary>
/// Body de PUT /api/executions/{id}/step-runs: o ACUMULADO de uma etapa conduzida pela CLI
/// externa (hook <c>usage_tracker</c>). Reenviar o mesmo acumulado e idempotente.
/// <c>CostUsd</c> nulo = custo nao reportado pela CLI.
/// </summary>
public record UpsertExternalStepRunRequest(
  string AgentName,
  int StepOrder,
  int? TurnIndex = null,
  DateTime? StartedAt = null,
  DateTime? EndedAt = null,
  int TokensUsed = 0,
  decimal? CostUsd = null,
  int? Turns = null,
  long? ApiDurationMs = null,
  string? OutputSummary = null,
  string? ExecutionMode = "Cli",
  /// <summary>A CLI nao expoe consumo: grava tokens desconhecidos ("nao medido"), nunca zero.</summary>
  bool TokensNotMeasured = false,
  /// <summary>Fonte do consumo, ex.: claude-transcript, codex-rollout, gemini-chat, copilot-session-state.</summary>
  string? UsageSource = null,
  long? InputTokens = null,
  long? OutputTokens = null,
  long? CacheReadTokens = null,
  long? CacheWriteTokens = null);

/// <summary>Body de POST /api/executions/{id}/hook-events.
/// HookName ex.: "file_scope_guard", "commit_no_verify_enforcer".
/// Status ex.: "ok", "warn", "block".</summary>
public record RecordHookEventRequest(
  string HookName,
  string Status,
  string? Output = null,
  string? Error = null,
  DateTime? StartedAt = null,
  DateTime? CompletedAt = null);

/// <summary>Body de POST /api/executions/{id}/approve-step. StepOrder e o step que o
/// operador estava vendo: se nao for o step corrente da execucao, a decisao e RECUSADA
/// em vez de aplicada as cegas no step que entrou no lugar. Omitir mantem o
/// comportamento antigo (decidir sem conferir). Approved=false rejeita.</summary>
public record ApproveExecutionStepRequest(
  bool Approved,
  /// <summary>Decimal na borda pela mesma razao do <see cref="StartStepRequest"/>: o
  /// operador pode estar vendo um turno de Mesa Redonda (1.11). A decisao vale para a
  /// ETAPA, entao o controller usa so a parte inteira.</summary>
  decimal? StepOrder = null,
  string? Feedback = null);
