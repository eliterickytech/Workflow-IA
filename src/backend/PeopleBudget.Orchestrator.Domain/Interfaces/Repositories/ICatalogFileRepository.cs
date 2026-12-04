using PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Repositorio dos arquivos de catalogo sem aggregate dedicado (RIC-191),
/// colecao `catalog_files`.</summary>
public interface ICatalogFileRepository
{
  Task<CatalogFile?> GetByIdAsync(CatalogFileId id, CancellationToken ct = default);
  Task<CatalogFile?> GetByNameAsync(string name, CancellationToken ct = default);
  Task<IReadOnlyList<CatalogFile>> ListAsync(CancellationToken ct = default);
  Task<IReadOnlyList<CatalogFile>> ListForSyncAsync(IReadOnlyCollection<Guid>? projectIds, CancellationToken ct = default);
  Task<IReadOnlyList<CatalogFile>> ListByCategoryAsync(string category, IReadOnlyCollection<Guid>? projectIds, CancellationToken ct = default);
  Task AddAsync(CatalogFile file, CancellationToken ct = default);
  Task UpdateAsync(CatalogFile file, CancellationToken ct = default);
  Task<bool> TryUpdateContentAsync(CatalogFile file, string expectedContent, CancellationToken ct = default);

  /// <summary>Remove o doc (usado apenas pelo prune explicito do CatalogSync, RIC-176).</summary>
  Task DeleteAsync(CatalogFileId id, CancellationToken ct = default);
}
