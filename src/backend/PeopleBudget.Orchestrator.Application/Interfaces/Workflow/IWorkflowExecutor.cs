using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Workflow;

public interface IWorkflowExecutor
{
  Task<WorkflowExecution> ExecuteAsync(
    WorkflowId workflowId,
    string sprint,
    string activity,
    string context,
    List<string> projects,
    UserId? userId = null,
    Guid? activityId = null,
    Guid? projectId = null,
    string? projectName = null,
    Guid? llmProviderOverrideId = null,
    string? executionRouteMode = null,
    CancellationToken ct = default);

  /// <summary>
  /// Conduz uma execucao ja reivindicada da fila, com o token do worker. O disparo apenas
  /// enfileira (RIC-119) — antes o workflow inteiro rodava dentro do request HTTP.
  /// </summary>
  Task<WorkflowExecution> RunClaimedAsync(WorkflowExecution execution, CancellationToken ct = default);

  Task<WorkflowExecution> ResumeAsync(
    Guid executionId,
    CancellationToken ct = default);
}
