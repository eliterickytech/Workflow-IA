using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoSharedInstructionRepository : ISharedInstructionRepository
{
  private readonly IMongoCollection<SharedInstruction> _collection;

  public MongoSharedInstructionRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<SharedInstruction>("shared_instructions");
  }

  public async Task<SharedInstruction?> GetByIdAsync(SharedInstructionId id, CancellationToken ct = default)
    => await _collection.Find(item => item.Id == id).FirstOrDefaultAsync(ct);

  public async Task<IReadOnlyList<SharedInstruction>> ListForProjectAsync(
    Guid? projectId, CancellationToken ct = default)
  {
    var builder = Builders<SharedInstruction>.Filter;
    var filter = builder.Eq(item => item.IsActive, true) &
                 (builder.Eq(item => item.ProjectId, null) | builder.Eq(item => item.ProjectId, projectId));

    return await _collection.Find(filter).SortBy(item => item.Order).ToListAsync(ct);
  }

  public async Task<IReadOnlyList<SharedInstruction>> ListAllAsync(CancellationToken ct = default)
    => await _collection
      .Find(FilterDefinition<SharedInstruction>.Empty)
      .SortBy(item => item.Order)
      .ToListAsync(ct);

  public Task AddAsync(SharedInstruction instruction, CancellationToken ct = default)
    => _collection.InsertOneAsync(instruction, cancellationToken: ct);

  public Task UpdateAsync(SharedInstruction instruction, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == instruction.Id,
      instruction,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
