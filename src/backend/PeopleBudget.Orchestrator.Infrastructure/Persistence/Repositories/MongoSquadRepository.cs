using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Squad;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoSquadRepository : ISquadRepository
{
  private readonly IMongoCollection<Squad> _collection;

  public MongoSquadRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Squad>("squads");
  }

  public Task<Squad?> GetByIdAsync(SquadId id, CancellationToken ct = default)
    => _collection.Find(s => s.Id == id).FirstOrDefaultAsync(ct)!;

  public Task<Squad?> GetBySlugAsync(string slug, CancellationToken ct = default)
    => _collection.Find(s => s.Slug == slug.ToLowerInvariant()).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<Squad>> ListAsync(bool? isActive = null, CancellationToken ct = default)
  {
    var filter = isActive.HasValue
      ? Builders<Squad>.Filter.Eq(s => s.IsActive, isActive.Value)
      : Builders<Squad>.Filter.Empty;
    return await _collection.Find(filter).SortBy(s => s.Name).ToListAsync(ct);
  }

  public Task AddAsync(Squad squad, CancellationToken ct = default)
    => _collection.InsertOneAsync(squad, cancellationToken: ct);

  public Task UpdateAsync(Squad squad, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        s => s.Id == squad.Id, squad,
        new ReplaceOptions { IsUpsert = false }, ct);
}
