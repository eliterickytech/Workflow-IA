using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Persistencia das definicoes de familia de catalogo (ADR-001, RIC-176).</summary>
public interface ICatalogFamilyRepository
{
  Task<CatalogFamily?> GetByIdAsync(CatalogFamilyId id, CancellationToken ct = default);
  Task<CatalogFamily?> GetByNameAsync(string name, CancellationToken ct = default);
  Task<IReadOnlyList<CatalogFamily>> ListAsync(bool? isActive = null, CancellationToken ct = default);
  Task AddAsync(CatalogFamily family, CancellationToken ct = default);
  Task UpdateAsync(CatalogFamily family, CancellationToken ct = default);
}
