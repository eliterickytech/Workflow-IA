using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IExecutionChecklistPlanWriter
{
  Task WriteAsync(ExecutionWorkspaceInfo workspace, ExecutionChecklistDto checklist, CancellationToken ct);
}
