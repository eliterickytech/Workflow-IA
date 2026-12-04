using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <inheritdoc cref="ICatalogSyncStore" />
public sealed class MongoCatalogSyncStore : ICatalogSyncStore
{
  private readonly IMongoCollection<CatalogSyncStateDocument> _states;
  private readonly IMongoCollection<CatalogSyncRunDocument> _runs;

  public MongoCatalogSyncStore(IMongoDatabase database)
  {
    _states = database.GetCollection<CatalogSyncStateDocument>("catalog_sync_state");
    _runs = database.GetCollection<CatalogSyncRunDocument>("catalog_sync_runs");
    EnsureScopeIndex();
  }

  /// <summary>O lock por escopo DEPENDE do indice unico (userId, projectId): sem ele o
  /// upsert concorrente insere um segundo doc do mesmo escopo em vez de falhar com
  /// duplicate key. A migration M160 cria o indice em producao; recriar indice
  /// existente e no-op barato, e o store so e construido em chamadas de sync.</summary>
  private void EnsureScopeIndex()
    => _states.Indexes.CreateOne(new CreateIndexModel<CatalogSyncStateDocument>(
      Builders<CatalogSyncStateDocument>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.ProjectId),
      new CreateIndexOptions { Name = "idx_catalog_sync_state_scope", Unique = true }));

  private static FilterDefinition<CatalogSyncStateDocument> ScopeFilter(CatalogSyncScope scope)
  {
    var f = Builders<CatalogSyncStateDocument>.Filter;
    return f.And(f.Eq(x => x.UserId, scope.UserId), f.Eq(x => x.ProjectId, scope.ProjectId));
  }

  public async Task<bool> TryAcquireLockAsync(CatalogSyncScope scope, string holder, TimeSpan ttl, CancellationToken ct = default)
  {
    var now = DateTime.UtcNow;
    var f = Builders<CatalogSyncStateDocument>.Filter;
    var filter = f.And(
      ScopeFilter(scope),
      f.Or(
        f.Eq(x => x.Lock, null),
        f.Lt("lock.expiresAt", now)));

    var update = Builders<CatalogSyncStateDocument>.Update
      .SetOnInsert(x => x.Id, Guid.NewGuid())
      .SetOnInsert(x => x.UserId, scope.UserId)
      .SetOnInsert(x => x.ProjectId, scope.ProjectId)
      .Set(
        x => x.Lock,
        new SyncLockDocument { Holder = holder, AcquiredAt = now, ExpiresAt = now + ttl });

    var opts = new FindOneAndUpdateOptions<CatalogSyncStateDocument>
    {
      IsUpsert = true,
      ReturnDocument = ReturnDocument.After
    };

    try
    {
      var result = await _states.FindOneAndUpdateAsync(filter, update, opts, ct);
      return result?.Lock?.Holder == holder;
    }
    catch (MongoCommandException e) when (e.Code == 11000)
    {
      return false;
    }
    catch (MongoWriteException e) when (e.WriteError?.Category == ServerErrorCategory.DuplicateKey)
    {
      return false;
    }
  }

  public Task ReleaseLockAsync(CatalogSyncScope scope, string holder, CancellationToken ct = default)
  {
    var f = Builders<CatalogSyncStateDocument>.Filter;
    var filter = f.And(ScopeFilter(scope), f.Eq("lock.holder", holder));
    var update = Builders<CatalogSyncStateDocument>.Update.Set(x => x.Lock, (SyncLockDocument?)null);
    return _states.UpdateOneAsync(filter, update, cancellationToken: ct);
  }

  public async Task<CatalogSyncStateDocument> GetStateAsync(CatalogSyncScope scope, CancellationToken ct = default)
  {
    var doc = await _states.Find(ScopeFilter(scope)).FirstOrDefaultAsync(ct);
    return doc ?? new CatalogSyncStateDocument { UserId = scope.UserId, ProjectId = scope.ProjectId };
  }

  public async Task SaveStatusAsync(
    CatalogSyncScope scope,
    IReadOnlyList<CatalogFamilyStatusDocument> families,
    DateTime scannedAt,
    CancellationToken ct = default)
  {
    var familyIds = families.Select(f => f.FamilyId).ToList();

    var pull = Builders<CatalogSyncStateDocument>.Update
      .SetOnInsert(x => x.Id, Guid.NewGuid())
      .SetOnInsert(x => x.UserId, scope.UserId)
      .SetOnInsert(x => x.ProjectId, scope.ProjectId)
      .Set(x => x.LastSyncAt, scannedAt)
      .PullFilter(x => x.Families, f => familyIds.Contains(f.FamilyId));
    await _states.UpdateOneAsync(ScopeFilter(scope), pull, new UpdateOptions { IsUpsert = true }, ct);

    if (families.Count > 0)
    {
      var push = Builders<CatalogSyncStateDocument>.Update.PushEach(x => x.Families, families);
      await _states.UpdateOneAsync(ScopeFilter(scope), push, cancellationToken: ct);
    }
  }

  public Task StartRunAsync(CatalogSyncRunDocument run, CancellationToken ct = default)
    => _runs.InsertOneAsync(run, cancellationToken: ct);

  public Task CompleteRunAsync(Guid runId, IReadOnlyList<CatalogRunItemDocument> items, DateTime finishedAt, CancellationToken ct = default)
  {
    var update = Builders<CatalogSyncRunDocument>.Update
      .Set(x => x.Items, items.ToList())
      .Set(x => x.FinishedAt, finishedAt);
    return _runs.UpdateOneAsync(x => x.Id == runId, update, cancellationToken: ct);
  }

  public async Task<IReadOnlyList<CatalogSyncRunDocument>> RecentRunsAsync(int limit, CancellationToken ct = default)
    => await _runs
      .Find(FilterDefinition<CatalogSyncRunDocument>.Empty)
      .SortByDescending(x => x.StartedAt)
      .Limit(limit)
      .ToListAsync(ct);

  public async Task<DateTime?> LastAppliedAtAsync(CatalogSyncScope scope, CancellationToken ct = default)
  {
    var run = await _runs.Find(r => r.UserId == scope.UserId && r.ProjectId == scope.ProjectId
      && r.ExecutedBy == scope.UserId && r.FinishedAt != null
      && (r.Mode == Domain.Enums.ECatalogSyncMode.Apply || r.Mode == Domain.Enums.ECatalogSyncMode.Seed))
      .SortByDescending(r => r.FinishedAt).FirstOrDefaultAsync(ct);
    return run?.FinishedAt;
  }
}
