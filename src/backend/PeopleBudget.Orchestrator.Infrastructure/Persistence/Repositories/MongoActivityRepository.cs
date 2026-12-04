using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoActivityRepository : IActivityRepository
{
  private readonly IMongoCollection<Activity> _collection;

  public MongoActivityRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Activity>("activities");
  }

  public async Task<Activity?> GetByIdAsync(ActivityId id, CancellationToken ct = default)
    => await _collection.Find(activity => activity.Id == id).FirstOrDefaultAsync(ct);

  public async Task<Activity?> GetByCodeAsync(string code, CancellationToken ct = default)
    => await _collection
      .Find(activity => activity.Code == code && activity.IsActive)
      .SortByDescending(activity => activity.CreatedAt)
      .FirstOrDefaultAsync(ct);

  public Task AddAsync(Activity activity, CancellationToken ct = default)
    => _collection.InsertOneAsync(activity, cancellationToken: ct);

  public Task UpdateAsync(Activity activity, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == activity.Id,
      activity,
      new ReplaceOptions { IsUpsert = false },
      ct);

  public async Task<bool> DeleteAsync(ActivityId id, CancellationToken ct = default)
  {
    var result = await _collection.DeleteOneAsync(item => item.Id == id, ct);
    return result.DeletedCount > 0;
  }

  public async Task<(IReadOnlyList<Activity> Items, int Total)> ListAsync(
    string? status,
    string? search,
    string? createdBy,
    string? projectId,
    string? subProjectId,
    int page,
    int pageSize,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    IReadOnlyCollection<Guid>? allowedSquadIds,
    CancellationToken ct = default)
  {
    var builder = Builders<Activity>.Filter;
    var combined = BuildBaseFilter(search, createdBy, projectId, subProjectId, allowedProjectIds, allowedSquadIds);

    if (!string.IsNullOrWhiteSpace(status)
        && Enum.TryParse<EExecutionStatus>(status, ignoreCase: true, out var statusEnum))
      combined = builder.And(combined, builder.Eq(a => a.LastExecutionStatusId, ExecutionStatusCatalog.GetId(statusEnum)));

    var safe = page < 1 ? 1 : page;
    var sz = pageSize < 1 ? 20 : pageSize > 100 ? 100 : pageSize;

    var total = (int)await _collection.CountDocumentsAsync(combined, cancellationToken: ct);
    var items = await _collection
      .Find(combined)
      .SortByDescending(a => a.CreatedAt)
      .Skip((safe - 1) * sz)
      .Limit(sz)
      .ToListAsync(ct);

    return (items, total);
  }

  public async Task<ActivityStatusCounts> GetStatusCountsAsync(
    string? search,
    string? createdBy,
    string? projectId,
    string? subProjectId,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    IReadOnlyCollection<Guid>? allowedSquadIds,
    CancellationToken ct = default)
  {
    var builder = Builders<Activity>.Filter;
    var baseFilter = BuildBaseFilter(search, createdBy, projectId, subProjectId, allowedProjectIds, allowedSquadIds);
    var active = builder.And(baseFilter, builder.Eq(a => a.IsActive, true));

    Task<long> Count(FilterDefinition<Activity> f) => _collection.CountDocumentsAsync(f, cancellationToken: ct);

    var total     = (int)await Count(baseFilter);
    var inactive  = (int)await Count(builder.And(baseFilter, builder.Eq(a => a.IsActive, false)));
    var pending   = (int)await Count(builder.And(active, builder.Or(
                          builder.Eq(a => a.LastExecutionStatusId, (Guid?)null),
                          builder.Eq(a => a.LastExecutionStatusId, ExecutionStatusCatalog.PendingId))));
    var running   = (int)await Count(builder.And(active, builder.Eq(a => a.LastExecutionStatusId, ExecutionStatusCatalog.RunningId)));
    var completed = (int)await Count(builder.And(active, builder.Eq(a => a.LastExecutionStatusId, ExecutionStatusCatalog.CompletedId)));
    var failed    = (int)await Count(builder.And(active, builder.Eq(a => a.LastExecutionStatusId, ExecutionStatusCatalog.FailedId)));

    return new ActivityStatusCounts(total, pending, running, completed, failed, inactive);
  }

  /// <summary>Monta o filtro comum a ListAsync e GetStatusCountsAsync (busca,
  /// escopo por createdBy, projeto, subprojeto e squad) — sem status nem paginacao.
  /// Escopo de squad (RIC-181): <c>In</c> sobre <c>SquadId</c>, entao atividade com
  /// squad nula nunca casa e colecao vazia nao retorna nada.</summary>
  private static FilterDefinition<Activity> BuildBaseFilter(
    string? search,
    string? createdBy,
    string? projectId,
    string? subProjectId,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    IReadOnlyCollection<Guid>? allowedSquadIds)
  {
    var builder = Builders<Activity>.Filter;
    var filters = new List<FilterDefinition<Activity>>();

    if (allowedProjectIds is not null)
      filters.Add(builder.In(a => a.ProjectId, allowedProjectIds));

    if (allowedSquadIds is not null)
      filters.Add(builder.In(a => a.SquadId, allowedSquadIds.Select(g => (Guid?)g)));

    if (!string.IsNullOrWhiteSpace(search))
      filters.Add(builder.Or(
        builder.Regex(a => a.Code, new MongoDB.Bson.BsonRegularExpression(search, "i")),
        builder.Regex(a => a.Title, new MongoDB.Bson.BsonRegularExpression(search, "i"))));

    if (!string.IsNullOrWhiteSpace(createdBy) && Guid.TryParse(createdBy, out var createdByGuid))
      filters.Add(builder.Eq(a => a.CreatedBy, createdByGuid));

    if (!string.IsNullOrWhiteSpace(projectId) && Guid.TryParse(projectId, out var projectGuid))
      filters.Add(builder.Eq(a => a.ProjectId, projectGuid));

    if (!string.IsNullOrWhiteSpace(subProjectId) && Guid.TryParse(subProjectId, out var subProjectGuid))
      filters.Add(builder.AnyEq("subProjectIds", subProjectGuid));

    return filters.Count > 0 ? builder.And(filters) : builder.Empty;
  }

  public async Task<IReadOnlyList<Activity>> GetRecentAsync(int limit, CancellationToken ct = default)
    => await _collection
      .Find(FilterDefinition<Activity>.Empty)
      .SortByDescending(a => a.CreatedAt)
      .Limit(limit)
      .ToListAsync(ct);

  public async Task<IReadOnlyList<Activity>> GetCompletedSinceAsync(DateTime since, CancellationToken ct = default)
    => await _collection
      .Find(a => a.LastExecutionStatusId == ExecutionStatusCatalog.CompletedId && a.LastExecutionCompletedAt >= since)
      .ToListAsync(ct);

  public async Task<IReadOnlyList<Activity>> GetActiveByProjectAsync(Guid projectId, CancellationToken ct = default)
    => await _collection
      .Find(a => a.ProjectId == projectId && a.IsActive)
      .ToListAsync(ct);

  public async Task<IReadOnlyList<Guid>> GetIdsBySquadsAsync(
    IReadOnlyCollection<Guid> squadIds,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    CancellationToken ct = default)
  {
    if (squadIds.Count == 0) return Array.Empty<Guid>();

    var b = Builders<Activity>.Filter;
    var filter = b.In(a => a.SquadId, squadIds.Select(s => (Guid?)s));

    if (allowedProjectIds is not null)
      filter = b.And(filter, b.In(a => a.ProjectId, allowedProjectIds));

    var found = await _collection
      .Find(filter)
      .Project(a => a.Id)
      .ToListAsync(ct);

    return found.Select(id => id.Value).ToList();
  }
}
