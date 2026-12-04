using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Role;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoRoleRepository : IRoleRepository
{
  private readonly IMongoCollection<Role> _collection;

  public MongoRoleRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Role>("roles");
  }

  public Task<Role?> GetByIdAsync(RoleId id, CancellationToken ct = default)
    => _collection.Find(r => r.Id == id).FirstOrDefaultAsync(ct)!;

  public Task<Role?> GetByNameAsync(string name, CancellationToken ct = default)
    => _collection.Find(r => r.Name == name).FirstOrDefaultAsync(ct)!;

  public Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default)
    => _collection.Find(r => r.Code == code).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<Role>> ListAsync(bool? isActive = null, CancellationToken ct = default)
  {
    var filter = isActive.HasValue
      ? Builders<Role>.Filter.Eq(r => r.IsActive, isActive.Value)
      : Builders<Role>.Filter.Empty;
    return await _collection.Find(filter).SortBy(r => r.Name).ToListAsync(ct);
  }

  public Task AddAsync(Role role, CancellationToken ct = default)
    => _collection.InsertOneAsync(role, cancellationToken: ct);

  public Task UpdateAsync(Role role, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        r => r.Id == role.Id, role,
        new ReplaceOptions { IsUpsert = false }, ct);
}
