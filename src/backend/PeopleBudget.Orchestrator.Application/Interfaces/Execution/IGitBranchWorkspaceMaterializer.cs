using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IGitBranchWorkspaceMaterializer
{
  Task<RepositoryCommandResult> MaterializeAsync(
    ExecutionWorkspaceInfo workspace,
    CancellationToken ct = default);
}
