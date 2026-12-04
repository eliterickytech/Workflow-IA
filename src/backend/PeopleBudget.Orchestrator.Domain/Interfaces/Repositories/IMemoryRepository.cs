using PeopleBudget.Orchestrator.Domain.Aggregates.Memory;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Repositorio das memorias do operador (RIC-80), colecao `memories`.</summary>
public interface IMemoryRepository
{
  Task<Memory?> GetByIdAsync(MemoryId id, CancellationToken ct = default);
  Task<IReadOnlyList<Memory>> FindAsync(ISpecification<Memory> spec, CancellationToken ct = default);
  Task AddAsync(Memory memory, CancellationToken ct = default);
  Task UpdateAsync(Memory memory, CancellationToken ct = default);

  /// <summary>Remove a memoria (usado apenas pelo prune explicito do CatalogSync, RIC-176).</summary>
  Task DeleteAsync(MemoryId id, CancellationToken ct = default);
}
