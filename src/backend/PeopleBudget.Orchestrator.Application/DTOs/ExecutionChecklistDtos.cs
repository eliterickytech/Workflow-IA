namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Item do checklist obrigatorio da execucao.</summary>
/// <param name="Id">Id estavel (<c>branch</c>, <c>ac-N</c>, <c>step-N</c>, <c>pull-request</c>, <c>tracker-comment</c>).</param>
/// <param name="Kind">Branch, Criterion, Step, AwaitingSteps, PullRequest ou TrackerComment.</param>
/// <param name="IsFixed">Item fixo (toda execucao) ou dinamico (criterio da ISSUE ou passo do agente).</param>
/// <param name="Title">Texto exibido.</param>
/// <param name="Order">Posicao na lista.</param>
/// <param name="Checked">Marcado.</param>
/// <param name="CheckedAt">Quando foi marcado (UTC).</param>
/// <param name="CheckedBy"><c>agent</c>, <c>system</c> ou e-mail.</param>
/// <param name="Evidence">Evidencia da marcacao.</param>
public sealed record ExecutionChecklistItemDto(
  string Id,
  string Kind,
  bool IsFixed,
  string Title,
  int Order,
  bool Checked,
  DateTime? CheckedAt,
  string? CheckedBy,
  string? Evidence,
  bool InApprovedScope = true,
  string? CriterionId = null, string Status = "Pending");

/// <summary>Checklist obrigatorio da execucao, exibido na linha do tempo.</summary>
/// <param name="ExecutionId">Execucao.</param>
/// <param name="Issue">Chave da ISSUE.</param>
/// <param name="CriteriaSource">Unresolved, Issue ou AgentSteps.</param>
/// <param name="IsComplete">Todos os itens marcados.</param>
/// <param name="PendingCount">Itens pendentes.</param>
/// <param name="UpdatedAt">Ultima alteracao (UTC).</param>
/// <param name="Items">Itens na ordem de exibicao.</param>
public sealed record ExecutionChecklistDto(
  Guid ExecutionId,
  string Issue,
  string CriteriaSource,
  bool IsComplete,
  int PendingCount,
  DateTime UpdatedAt,
  IReadOnlyList<ExecutionChecklistItemDto> Items,
  IReadOnlyList<StageChecklistDto>? Stages = null,
  int StagePolicyVersion = 0,
  int SnapshotVersion = 0,
  AcceptanceScopeDto? AcceptanceScope = null);

public sealed record AcceptanceScopeDto(Guid Id, int StepOrder, Guid StepRunId, DateTime RequestedAt,
  IReadOnlyList<Domain.Aggregates.Workflow.AcceptanceScopeCriterion> Criteria,
  IReadOnlyList<string>? ApprovedCriterionIds, Guid? ApprovedBy, DateTime? ApprovedAt, Guid? GateId, string? NoImpactReason = null);

public sealed record StageChecklistDto(int StepOrder, string AgentName, Guid? StepRunId,
  int CheckedCount, IReadOnlyList<StageChecklistItemDto> Items,
  IReadOnlyList<ExecutionChecklistItemDto>? DevelopmentItems = null, string? PlanPath = null,
  string? RepositoryName = null, AcceptanceScopeDto? AcceptanceScope = null, bool PlanRegistered = false);

public sealed record StageChecklistItemDto(string Id, string Title, bool Checked,
  string? Evidence, DateTime? CheckedAt, bool NotApplicable = false, bool SystemOnly = false, string Status = "Pending");

/// <summary>Marcacao do sistema num item fixo (gate de entrega do harness).</summary>
/// <param name="Kind">branch, pull-request ou tracker-comment.</param>
/// <param name="Evidence">Evidencia verificada.</param>
public sealed record ExecutionChecklistSystemMarkRequest(string Kind, string Evidence);
