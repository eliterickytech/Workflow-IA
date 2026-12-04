using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoHookEventRepository : IHookEventRepository
{
  private const int MaxWindow = 50000;

  private readonly IMongoCollection<HookEvent> _collection;

  public MongoHookEventRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<HookEvent>("hook_events");
  }

  public Task AddAsync(HookEvent ev, CancellationToken ct = default)
    => _collection.InsertOneAsync(ev, cancellationToken: ct);

  public async Task<IReadOnlyList<HookEvent>> ListSinceAsync(DateTime since, Guid? projectId = null, CancellationToken ct = default)
  {
    var filter = Builders<HookEvent>.Filter.Gte(e => e.CreatedAt, since);
    if (projectId is { } project)
      filter &= Builders<HookEvent>.Filter.Eq(e => e.ProjectId, project);

    return await _collection
      .Find(filter)
      .SortByDescending(e => e.CreatedAt)
      .Limit(MaxWindow)
      .ToListAsync(ct);
  }

  public async Task<IReadOnlyList<HookEvent>> ListByExecutionAsync(string executionId, CancellationToken ct = default)
    => await _collection
      .Find(e => e.ExecutionId == executionId)
      .SortBy(e => e.CreatedAt)
      .ToListAsync(ct);

  public async Task<IReadOnlyList<HookEvent>> ListByExecutionsAsync(
    IReadOnlyCollection<string> executionIds,
    CancellationToken ct = default)
  {
    var ids = executionIds
      .Where(id => !string.IsNullOrWhiteSpace(id))
      .Select(id => id.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
    if (ids.Count == 0) return Array.Empty<HookEvent>();

    var filter = Builders<HookEvent>.Filter.In(e => e.ExecutionId, ids);
    var projection = Builders<HookEvent>.Projection
      .Exclude(e => e.Output)
      .Exclude(e => e.Error);

    return await _collection
      .Find(filter)
      .Project<HookEvent>(projection)
      .SortBy(e => e.CreatedAt)
      .Limit(MaxWindow)
      .ToListAsync(ct);
  }
}
