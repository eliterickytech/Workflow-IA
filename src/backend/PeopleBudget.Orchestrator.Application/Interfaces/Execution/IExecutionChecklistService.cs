using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

/// <summary>
/// Checklist obrigatorio da execucao com ISSUE (ver
/// <see cref="Domain.Aggregates.Workflow.ExecutionChecklist"/>): montagem a partir dos criterios de
/// aceite da ISSUE, marcacao pelo agente e pelo sistema e a regra que impede concluir com item pendente.
/// </summary>
public interface IExecutionChecklistService
{
  Task RegisterAgentWorkspaceAsync(Guid executionId, int stepOrder, Guid stepRunId,
    Domain.Aggregates.Workflow.ExecutionWorkspaceInfo workspace, CancellationToken ct = default);
  Task<ExecutionChecklistDto> SetAgentPlanAsync(Guid executionId, int stepOrder, Guid stepRunId,
    IReadOnlyList<Domain.Aggregates.Workflow.AgentPlanCriterionInput> criteria, string? noImpactReason, CancellationToken ct = default);
  Task<ExecutionChecklistDto> ApproveAcceptanceScopeAsync(Guid executionId, int stepOrder, Guid gateId,
    Guid actor, IReadOnlyList<string>? approvedCriterionIds, CancellationToken ct = default, Guid? expectedScopeId = null);
  Task SynchronizePlanAsync(Guid executionId, CancellationToken ct = default);
  Task<ExecutionChecklistDto> CheckStageAsync(Guid executionId, int stepOrder, Guid stepRunId,
    string itemId, string evidence, bool notApplicable, CancellationToken ct = default, bool succeeded = true);
  Task EnsureStageCompleteAsync(Guid executionId, int stepOrder, CancellationToken ct = default);
  /// <summary>Monta o checklist quando falta (execucao em andamento com ISSUE) e devolve. Null quando a
  /// execucao nao existe, nao tem ISSUE ou ja terminou sem checklist.</summary>
  Task<ExecutionChecklistDto?> EnsureAsync(Guid executionId, CancellationToken ct = default);

  /// <summary>Registra os passos de desenvolvimento do agente (so para ISSUE sem criterios de aceite).</summary>
  Task<ExecutionChecklistDto> SetStepsAsync(Guid executionId, IReadOnlyList<string> steps, CancellationToken ct = default);

  /// <summary>Marca um item com evidencia.</summary>
  Task<ExecutionChecklistDto> CheckAsync(
    Guid executionId, string itemId, string evidence, string? checkedBy, CancellationToken ct = default);

  /// <summary>Marcacao do sistema num item fixo com a evidencia verificada. Nunca lanca por falta de
  /// checklist: devolve null.</summary>
  Task<ExecutionChecklistDto?> MarkSystemAsync(
    Guid executionId, EChecklistItemKind kind, string evidence, CancellationToken ct = default);

  /// <summary>Recusa (<see cref="ExecutionChecklistPendingException"/>) quando o checklist da execucao tem
  /// item pendente. Execucao sem checklist (sem ISSUE ou anterior a regra) passa.</summary>
  Task EnsureCompleteAsync(Guid executionId, CancellationToken ct = default);
}

/// <summary>Conclusao recusada: o checklist obrigatorio tem item pendente.</summary>
public sealed class ExecutionChecklistPendingException : Domain.Exceptions.DomainException
{
  public ExecutionChecklistPendingException(string message, IReadOnlyList<string> pendingItemIds) : base(message)
    => PendingItemIds = pendingItemIds;

  /// <summary>Ids dos itens pendentes.</summary>
  public IReadOnlyList<string> PendingItemIds { get; }
}
