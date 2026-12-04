using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoUserSyncControlRepository : IUserSyncControlRepository
{
  private readonly IMongoCollection<UserSyncControl> _collection;

  public MongoUserSyncControlRepository(IMongoDatabase database)
    => _collection = database.GetCollection<UserSyncControl>("user_sync_control");

  public Task<UserSyncControl?> GetAsync(Guid userId, Guid projectId, CancellationToken ct = default)
    => _collection
      .Find(c => c.UserId == userId && c.ProjectId == projectId)
      .FirstOrDefaultAsync(ct)!;

  public Task SaveAsync(UserSyncControl control, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        c => c.Id == control.Id, control,
        new ReplaceOptions { IsUpsert = true }, ct);
}
