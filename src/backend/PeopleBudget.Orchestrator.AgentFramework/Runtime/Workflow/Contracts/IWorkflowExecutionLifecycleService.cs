using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;

public interface IWorkflowExecutionLifecycleService
{
  Task ValidateStageChecklistAsync(WorkflowExecution execution, int stepOrder, CancellationToken ct);
  Task ValidateImplementationAsync(WorkflowExecution execution, string agentName, int stepOrder,
    ExecutionWorkspaceInfo? workspace, IReadOnlyDictionary<string, IReadOnlyList<string>>? fields, CancellationToken ct,
    string? output = null, bool editedDirectly = false);
  Task ResolveWorkspaceAsync(
    WorkflowExecution execution,
    IReadOnlyCollection<string> projects,
    string activity,
    UserId? userId,
    CancellationToken ct);

  Task MaterializeBranchAsync(
    WorkflowExecution execution,
    CancellationToken ct);

  Task RunRepositoryPostExecutionGatesAsync(
    WorkflowExecution execution,
    CancellationToken ct);

  Task ApplyImplementationAsync(
    WorkflowExecution execution,
    string output,
    CancellationToken ct);

  void SaveStepOutputArtifact(
    WorkflowExecution execution,
    WorkflowStep step,
    string output,
    string activity);

  /// <summary>
  /// Comentario de entrega na ISSUE (resumo e links dos PRs do campo <c>prs</c>) depois que a
  /// execucao terminou as etapas e antes da transicao para concluida. O checklist incompleto
  /// impede a conclusao; o desfecho da publicacao fica registrado.
  /// </summary>
  Task PublishDeliveryToTrackerAsync(
    WorkflowExecution execution,
    CancellationToken ct);

  Task DistillMemoryAsync(
    WorkflowExecution execution,
    CancellationToken ct);

  Task PersistAsync(
    WorkflowExecution execution,
    CancellationToken ct);
}
