using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IRepositoryTestRunner
{
  Task<RepositoryCommandResult> RunAsync(
    ExecutionWorkspaceInfo workspace,
    CancellationToken ct = default);
}
