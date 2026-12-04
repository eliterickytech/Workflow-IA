using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Technology;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoTechnologyRepository : ITechnologyRepository
{
  private readonly IMongoCollection<Technology> _collection;

  public MongoTechnologyRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Technology>("technologies");
  }

  public Task<Technology?> GetByIdAsync(TechnologyId id, CancellationToken ct = default)
    => _collection.Find(t => t.Id == id).FirstOrDefaultAsync(ct)!;

  public Task<Technology?> GetByNameAsync(string name, CancellationToken ct = default)
    => _collection.Find(t => t.Name == name).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<Technology>> ListAsync(bool? isActive = null, CancellationToken ct = default)
  {
    var filter = isActive.HasValue
      ? Builders<Technology>.Filter.Eq(t => t.IsActive, isActive.Value)
      : Builders<Technology>.Filter.Empty;
    return await _collection.Find(filter).SortBy(t => t.Name).ToListAsync(ct);
  }

  public Task AddAsync(Technology technology, CancellationToken ct = default)
    => _collection.InsertOneAsync(technology, cancellationToken: ct);

  public Task UpdateAsync(Technology technology, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        t => t.Id == technology.Id, technology,
        new ReplaceOptions { IsUpsert = false }, ct);
}
