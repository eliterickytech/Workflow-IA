using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoPrerequisiteRepository : IPrerequisiteRepository
{
  private readonly IMongoCollection<Prerequisite> _collection;

  public MongoPrerequisiteRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Prerequisite>("prerequisites");
  }

  public async Task<IReadOnlyList<Prerequisite>> ListActiveAsync(CancellationToken ct = default)
    => await _collection
      .Find(item => item.IsActive)
      .SortBy(item => item.Order)
      .ToListAsync(ct);

  public async Task<IReadOnlyList<Prerequisite>> ListActiveByKindAsync(
    EPrerequisiteKind kind, CancellationToken ct = default)
    => await _collection
      .Find(item => item.IsActive && item.Kind == kind)
      .SortBy(item => item.Order)
      .ToListAsync(ct);

  public async Task<Prerequisite?> GetCliByProviderNameAsync(
    string providerName, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(providerName))
      return null;

    var target = providerName.Trim();
    return await _collection
      .Find(item => item.IsActive
        && item.Kind == EPrerequisiteKind.Cli
        && item.ProviderName == target)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<Prerequisite?> GetByKeyAsync(string key, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(key))
      return null;

    var target = key.Trim();
    return await _collection
      .Find(item => item.Key == target)
      .FirstOrDefaultAsync(ct);
  }
}
