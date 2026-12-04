using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;

public interface IWorkflowStepRuntimeService
{
  Task<WorkflowStepExecutionResult> ExecuteAsync(
    WorkflowStepExecutionContext context,
    CancellationToken ct);
}
