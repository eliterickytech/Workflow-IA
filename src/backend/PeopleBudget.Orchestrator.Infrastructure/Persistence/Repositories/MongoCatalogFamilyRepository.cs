using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Persistencia Mongo das definicoes de familia (colecao catalog_families, ADR-001).</summary>
public class MongoCatalogFamilyRepository : ICatalogFamilyRepository
{
  private readonly IMongoCollection<CatalogFamily> _collection;

  public MongoCatalogFamilyRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<CatalogFamily>("catalog_families");
  }

  public Task<CatalogFamily?> GetByIdAsync(CatalogFamilyId id, CancellationToken ct = default)
    => _collection.Find(f => f.Id == id).FirstOrDefaultAsync(ct)!;

  public Task<CatalogFamily?> GetByNameAsync(string name, CancellationToken ct = default)
    => _collection.Find(f => f.Name == name).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<CatalogFamily>> ListAsync(bool? isActive = null, CancellationToken ct = default)
  {
    var filter = isActive.HasValue
      ? Builders<CatalogFamily>.Filter.Eq(f => f.IsActive, isActive.Value)
      : Builders<CatalogFamily>.Filter.Empty;
    return await _collection.Find(filter).SortBy(f => f.Name).ToListAsync(ct);
  }

  public Task AddAsync(CatalogFamily family, CancellationToken ct = default)
    => _collection.InsertOneAsync(family, cancellationToken: ct);

  public Task UpdateAsync(CatalogFamily family, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        f => f.Id == family.Id, family,
        new ReplaceOptions { IsUpsert = false }, ct);
}
