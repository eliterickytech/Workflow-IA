using PeopleBudget.Orchestrator.Domain.Aggregates.Technology;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface ITechnologyRepository
{
  Task<Technology?> GetByIdAsync(TechnologyId id, CancellationToken ct = default);
  Task<Technology?> GetByNameAsync(string name, CancellationToken ct = default);
  Task<IReadOnlyList<Technology>> ListAsync(bool? isActive = null, CancellationToken ct = default);
  Task AddAsync(Technology technology, CancellationToken ct = default);
  Task UpdateAsync(Technology technology, CancellationToken ct = default);
}
