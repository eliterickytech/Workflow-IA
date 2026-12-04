using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Persistencia Mongo dos arquivos de catalogo (colecao catalog_files, RIC-191).</summary>
public class MongoCatalogFileRepository : ICatalogFileRepository
{
  private readonly IMongoCollection<CatalogFile> _collection;

  public MongoCatalogFileRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<CatalogFile>("catalog_files");
    EnsureNameIndex();
  }

  /// <summary>O Name (caminho relativo a .ai/) e a chave de identidade do sync;
  /// o indice unico impede docs duplicados num import concorrente. Recriar indice
  /// existente e no-op barato (padrao MongoCatalogSyncStore).</summary>
  private void EnsureNameIndex()
    => _collection.Indexes.CreateOne(new CreateIndexModel<CatalogFile>(
      Builders<CatalogFile>.IndexKeys.Ascending(f => f.Name),
      new CreateIndexOptions { Name = "idx_catalog_files_name", Unique = true }));

  public Task<CatalogFile?> GetByIdAsync(CatalogFileId id, CancellationToken ct = default)
    => _collection.Find(f => f.Id == id).FirstOrDefaultAsync(ct)!;

  public Task<CatalogFile?> GetByNameAsync(string name, CancellationToken ct = default)
    => _collection.Find(f => f.Name == name).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<CatalogFile>> ListAsync(CancellationToken ct = default)
    => await _collection.Find(Builders<CatalogFile>.Filter.Empty).SortBy(f => f.Name).ToListAsync(ct);

  public async Task<IReadOnlyList<CatalogFile>> ListForSyncAsync(IReadOnlyCollection<Guid>? projectIds, CancellationToken ct = default)
  {
    var filters = Builders<CatalogFile>.Filter;
    var filter = filters.Ne(f => f.Category, "lessons-learned");
    if (projectIds is not null)
      filter &= filters.Eq(f => f.ProjectId, null) | filters.In(f => f.ProjectId, projectIds.Select(id => (Guid?)id));
    return await _collection.Find(filter).SortBy(f => f.Name).ToListAsync(ct);
  }

  public async Task<IReadOnlyList<CatalogFile>> ListByCategoryAsync(string category,
    IReadOnlyCollection<Guid>? projectIds, CancellationToken ct = default)
  {
    var filters = Builders<CatalogFile>.Filter;
    var filter = filters.Eq(f => f.Category, category);
    if (projectIds is not null)
      filter &= filters.In(f => f.ProjectId, projectIds.Select(id => (Guid?)id));
    return await _collection.Find(filter).SortBy(f => f.Name).ToListAsync(ct);
  }

  public Task AddAsync(CatalogFile file, CancellationToken ct = default)
    => _collection.InsertOneAsync(file, cancellationToken: ct);

  public Task UpdateAsync(CatalogFile file, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        f => f.Id == file.Id, file,
        new ReplaceOptions { IsUpsert = false }, ct);

  public Task DeleteAsync(CatalogFileId id, CancellationToken ct = default)
    => _collection.DeleteOneAsync(f => f.Id == id, ct);

  public async Task<bool> TryUpdateContentAsync(CatalogFile file, string expectedContent, CancellationToken ct = default)
  {
    var result = await _collection.ReplaceOneAsync(
      f => f.Id == file.Id && f.Content == expectedContent && f.Category == file.Category && f.ProjectId == file.ProjectId,
      file, cancellationToken: ct);
    return result.MatchedCount == 1;
  }
}
