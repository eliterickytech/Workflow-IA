using PeopleBudget.Orchestrator.Domain.Aggregates.Tool;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IToolRepository
{
  Task<IReadOnlyList<Tool>> ListActiveAsync(CancellationToken ct = default);
  Task<Tool?> GetByIdAsync(ToolId id, CancellationToken ct = default);
  Task<Tool?> GetByNameAsync(string name, CancellationToken ct = default);
  Task AddAsync(Tool tool, CancellationToken ct = default);
  Task UpdateAsync(Tool tool, CancellationToken ct = default);
}
