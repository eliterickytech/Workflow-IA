using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoNotificationRepository : INotificationRepository
{
  private readonly IMongoCollection<NotificationAggregate> _collection;

  public MongoNotificationRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<NotificationAggregate>("notifications");
  }

  public async Task<NotificationAggregate?> GetByIdAsync(NotificationId id, CancellationToken ct = default)
    => await _collection.Find(n => n.Id == id).FirstOrDefaultAsync(ct);

  public Task AddAsync(NotificationAggregate notification, CancellationToken ct = default)
    => _collection.InsertOneAsync(notification, cancellationToken: ct);

  public Task UpdateAsync(NotificationAggregate notification, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == notification.Id,
      notification,
      new ReplaceOptions { IsUpsert = false },
      ct);

  public async Task<(IReadOnlyList<NotificationAggregate> Items, int Total)> ListByUserAsync(
    Guid userId,
    Guid? projectId,
    bool unreadOnly,
    int page,
    int pageSize,
    CancellationToken ct = default)
  {
    var filter = BuildScopeFilter(userId, projectId, unreadOnly);

    var safe = page < 1 ? 1 : page;
    var sz = pageSize < 1 ? 20 : pageSize > 100 ? 100 : pageSize;

    var total = (int)await _collection.CountDocumentsAsync(filter, cancellationToken: ct);
    var items = await _collection
      .Find(filter)
      .SortByDescending(n => n.CreatedAt)
      .Skip((safe - 1) * sz)
      .Limit(sz)
      .ToListAsync(ct);

    return (items, total);
  }

  public async Task<int> CountUnreadAsync(Guid userId, Guid? projectId, CancellationToken ct = default)
    => (int)await _collection.CountDocumentsAsync(
      BuildScopeFilter(userId, projectId, unreadOnly: true), cancellationToken: ct);

  public async Task<int> MarkAllReadAsync(Guid userId, Guid? projectId, CancellationToken ct = default)
  {
    var update = Builders<NotificationAggregate>.Update
      .Set(n => n.IsRead, true)
      .Set(n => n.UpdatedAt, DateTime.UtcNow);

    var result = await _collection.UpdateManyAsync(
      BuildScopeFilter(userId, projectId, unreadOnly: true), update, cancellationToken: ct);

    return (int)result.ModifiedCount;
  }

  public async Task<NotificationAggregate?> GetActiveBySourceAsync(
    Guid userId, string sourceKey, CancellationToken ct = default)
  {
    var b = Builders<NotificationAggregate>.Filter;
    var filter = b.And(
      b.Eq(n => n.UserId, userId),
      b.Eq(n => n.SourceKey, sourceKey),
      b.Eq(n => n.IsActive, true));
    return await _collection.Find(filter).SortByDescending(n => n.CreatedAt).FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<NotificationAggregate>> ListActiveBySourceAsync(
    string sourceKey, CancellationToken ct = default)
  {
    var b = Builders<NotificationAggregate>.Filter;
    var filter = b.And(b.Eq(n => n.SourceKey, sourceKey), b.Eq(n => n.IsActive, true));
    return await _collection.Find(filter).ToListAsync(ct);
  }

  /// <summary>Filtro base: notificacoes ativas do usuario, opcionalmente restritas
  /// a um projeto e/ou apenas as nao lidas.</summary>
  private static FilterDefinition<NotificationAggregate> BuildScopeFilter(
    Guid userId, Guid? projectId, bool unreadOnly)
  {
    var builder = Builders<NotificationAggregate>.Filter;
    var filters = new List<FilterDefinition<NotificationAggregate>>
    {
      builder.Eq(n => n.UserId, userId),
      builder.Eq(n => n.IsActive, true)
    };

    if (projectId.HasValue && projectId.Value != Guid.Empty)
      filters.Add(builder.Eq(n => n.ProjectId, projectId.Value));

    if (unreadOnly)
      filters.Add(builder.Eq(n => n.IsRead, false));

    return builder.And(filters);
  }
}
