using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IRepositoryImplementationRunner
{
  Task<RepositoryCommandResult> RunAsync(
    ExecutionWorkspaceInfo workspace,
    string implementationOutput,
    CancellationToken ct = default);
}
