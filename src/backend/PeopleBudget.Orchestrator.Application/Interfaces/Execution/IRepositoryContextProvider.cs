using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IRepositoryContextProvider
{
  Task<string> BuildContextAsync(
    ExecutionWorkspaceInfo workspace,
    string activity,
    IReadOnlyCollection<string> projects,
    CancellationToken ct = default);
}
