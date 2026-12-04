using PeopleBudget.Orchestrator.Domain.Aggregates.Squad;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface ISquadRepository
{
  Task<Squad?> GetByIdAsync(SquadId id, CancellationToken ct = default);
  Task<Squad?> GetBySlugAsync(string slug, CancellationToken ct = default);
  Task<IReadOnlyList<Squad>> ListAsync(bool? isActive = null, CancellationToken ct = default);
  Task AddAsync(Squad squad, CancellationToken ct = default);
  Task UpdateAsync(Squad squad, CancellationToken ct = default);
}
