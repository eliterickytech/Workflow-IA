using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoUserProjectWorkspaceRepository : IUserProjectWorkspaceRepository
{
  private readonly IMongoCollection<UserProjectWorkspace> _collection;

  public MongoUserProjectWorkspaceRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<UserProjectWorkspace>("user_project_workspaces");
  }

  public async Task<UserProjectWorkspace?> GetByUserAndSubProjectIdAsync(
    UserId userId,
    SubProjectId subProjectId,
    CancellationToken ct = default)
  {
    return await _collection
      .Find(workspace => workspace.UserId == userId &&
                         workspace.SubProjectId == subProjectId &&
                         workspace.IsActive)
      .FirstOrDefaultAsync(ct);
  }

  public Task AddAsync(UserProjectWorkspace workspace, CancellationToken ct = default)
    => _collection.InsertOneAsync(workspace, cancellationToken: ct);

  public Task UpdateAsync(UserProjectWorkspace workspace, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == workspace.Id,
      workspace,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
