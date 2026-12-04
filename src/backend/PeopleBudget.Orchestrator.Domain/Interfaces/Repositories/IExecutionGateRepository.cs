using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IExecutionGateRepository
{
  Task<ExecutionGate?> GetByIdAsync(Guid id, CancellationToken ct = default);
  Task<ExecutionGate?> GetActiveAsync(Guid executionId, string gateName, CancellationToken ct = default);
  Task<IReadOnlyList<ExecutionGate>> ListByExecutionAsync(Guid executionId, CancellationToken ct = default);
  Task<IReadOnlyList<ExecutionGate>> ListByActivityAsync(Guid activityId, CancellationToken ct = default);
  Task<IReadOnlyList<ExecutionGate>> ListPendingAsync(CancellationToken ct = default);
  Task AddAsync(ExecutionGate gate, CancellationToken ct = default);
  Task UpdateAsync(ExecutionGate gate, CancellationToken ct = default);
}
