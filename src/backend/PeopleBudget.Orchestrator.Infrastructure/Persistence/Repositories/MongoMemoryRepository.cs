using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Memory;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoMemoryRepository : IMemoryRepository
{
  private readonly IMongoCollection<Memory> _collection;

  public MongoMemoryRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Memory>("memories");
  }

  public async Task<Memory?> GetByIdAsync(MemoryId id, CancellationToken ct = default)
  {
    return await _collection
      .Find(m => m.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<Memory>> FindAsync(ISpecification<Memory> spec, CancellationToken ct = default)
  {
    var filter = Builders<Memory>.Filter.Where(spec.ToExpression());
    return await _collection.Find(filter).ToListAsync(ct);
  }

  public async Task AddAsync(Memory memory, CancellationToken ct = default)
  {
    await _collection.InsertOneAsync(memory, cancellationToken: ct);
  }

  public async Task UpdateAsync(Memory memory, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      m => m.Id == memory.Id,
      memory,
      new ReplaceOptions { IsUpsert = false },
      ct);
  }

  public Task DeleteAsync(MemoryId id, CancellationToken ct = default)
    => _collection.DeleteOneAsync(m => m.Id == id, ct);
}
