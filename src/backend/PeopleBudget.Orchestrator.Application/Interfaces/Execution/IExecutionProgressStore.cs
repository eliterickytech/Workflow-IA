using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IExecutionProgressStore
{
  Task SaveAsync(ExecutionProgressSnapshot snapshot, CancellationToken ct);
  Task<IReadOnlyList<ExecutionProgressSnapshot>> GetAsync(Guid executionId, CancellationToken ct);
}
