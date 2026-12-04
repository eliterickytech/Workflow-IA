using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoAuditLogRepository : IAuditLogRepository
{
  private const int MaxPageSize = 200;
  private const int DefaultPageSize = 20;

  private readonly IMongoCollection<AuditLog> _collection;

  public MongoAuditLogRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<AuditLog>("audit_logs");
  }

  public Task AddAsync(AuditLog log, CancellationToken ct = default)
    => _collection.InsertOneAsync(log, cancellationToken: ct);

  public async Task<(IReadOnlyList<AuditLog> Items, int Total)> ListAsync(
    string? action,
    string? actorUserId,
    string? targetUserId,
    DateTime? from,
    DateTime? to,
    int page,
    int pageSize,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default,
    string? originIssueKey = null)
  {
    var builder = Builders<AuditLog>.Filter;
    var filters = new List<FilterDefinition<AuditLog>>();

    if (!string.IsNullOrWhiteSpace(originIssueKey))
      filters.Add(builder.Eq(x => x.OriginIssueKey, originIssueKey.Trim().ToUpperInvariant()));

    if (allowedProjectIds is not null)
      filters.Add(builder.In(x => x.ProjectId, allowedProjectIds.Select(g => (Guid?)g)));

    if (!string.IsNullOrWhiteSpace(action))
      filters.Add(builder.Eq(x => x.Action, action.Trim()));

    if (!string.IsNullOrWhiteSpace(actorUserId))
      filters.Add(builder.Eq(x => x.ActorUserId, actorUserId.Trim()));

    if (!string.IsNullOrWhiteSpace(targetUserId))
      filters.Add(builder.Eq(x => x.TargetUserId, targetUserId.Trim()));

    if (from.HasValue)
      filters.Add(builder.Gte(x => x.Timestamp, from.Value));

    if (to.HasValue)
      filters.Add(builder.Lte(x => x.Timestamp, to.Value));

    var combined = filters.Count > 0 ? builder.And(filters) : builder.Empty;

    var safePage = page < 1 ? 1 : page;
    var safeSize = pageSize < 1 ? DefaultPageSize : (pageSize > MaxPageSize ? MaxPageSize : pageSize);

    var total = (int)await _collection.CountDocumentsAsync(combined, cancellationToken: ct);

    var items = await _collection
      .Find(combined)
      .SortByDescending(x => x.Timestamp)
      .Skip((safePage - 1) * safeSize)
      .Limit(safeSize)
      .ToListAsync(ct);

    return (items, total);
  }

  public async Task<IReadOnlyList<AuditLog>> ListByActionSinceAsync(
    string action,
    DateTime sinceUtc,
    string? detailKey,
    string? detailPattern,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    int limit,
    CancellationToken ct = default)
  {
    var builder = Builders<AuditLog>.Filter;
    var filters = new List<FilterDefinition<AuditLog>>
    {
      builder.Eq(x => x.Action, action.Trim()),
      builder.Gte(x => x.Timestamp, sinceUtc),
    };

    if (allowedProjectIds is not null)
      filters.Add(builder.In(x => x.ProjectId, allowedProjectIds.Select(g => (Guid?)g)));

    if (!string.IsNullOrWhiteSpace(detailKey) && !string.IsNullOrWhiteSpace(detailPattern))
      filters.Add(builder.Regex($"details.{detailKey.Trim()}", new BsonRegularExpression(detailPattern, "i")));

    return await _collection
      .Find(builder.And(filters))
      .SortByDescending(x => x.Timestamp)
      .Limit(limit < 1 ? 1 : limit)
      .ToListAsync(ct);
  }

  public async Task<int> CountByActionAndTargetEmailAsync(
    string action,
    string targetEmail,
    DateTime sinceUtc,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(action) || string.IsNullOrWhiteSpace(targetEmail))
      return 0;

    var builder = Builders<AuditLog>.Filter;
    var filter = builder.And(
      builder.Eq(x => x.Action, action.Trim()),
      builder.Eq(x => x.TargetEmail, targetEmail.Trim().ToLowerInvariant()),
      builder.Gte(x => x.Timestamp, sinceUtc));

    return (int)await _collection.CountDocumentsAsync(filter, cancellationToken: ct);
  }

  public async Task<AuditSummaryCounts> SummaryAsync(
    string? action,
    string? actorUserId,
    string? targetUserId,
    DateTime? from,
    DateTime? to,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    DateTime todayStartUtc,
    CancellationToken ct = default)
  {
    var builder = Builders<AuditLog>.Filter;
    var baseFilters = new List<FilterDefinition<AuditLog>>();

    if (allowedProjectIds is not null)
      baseFilters.Add(builder.In(x => x.ProjectId, allowedProjectIds.Select(g => (Guid?)g)));
    if (!string.IsNullOrWhiteSpace(action))
      baseFilters.Add(builder.Eq(x => x.Action, action.Trim()));
    if (!string.IsNullOrWhiteSpace(actorUserId))
      baseFilters.Add(builder.Eq(x => x.ActorUserId, actorUserId.Trim()));
    if (!string.IsNullOrWhiteSpace(targetUserId))
      baseFilters.Add(builder.Eq(x => x.TargetUserId, targetUserId.Trim()));
    if (from.HasValue)
      baseFilters.Add(builder.Gte(x => x.Timestamp, from.Value));
    if (to.HasValue)
      baseFilters.Add(builder.Lte(x => x.Timestamp, to.Value));

    var baseFilter = baseFilters.Count > 0 ? builder.And(baseFilters) : builder.Empty;

    async Task<int> CountAsync(FilterDefinition<AuditLog> extra)
      => (int)await _collection.CountDocumentsAsync(builder.And(baseFilter, extra), cancellationToken: ct);

    var total = (int)await _collection.CountDocumentsAsync(baseFilter, cancellationToken: ct);
    var today = await CountAsync(builder.Gte(x => x.Timestamp, todayStartUtc));
    var failures = await CountAsync(builder.Eq(x => x.Result, AuditResult.Failure));
    var denied = await CountAsync(builder.Eq(x => x.Result, AuditResult.Denied));
    var sensitive = await CountAsync(builder.Eq(x => x.Category, AuditCategory.Security));

    return new AuditSummaryCounts(today, failures, denied, sensitive, total);
  }

  public async Task SetHttpResponseAsync(
    string id,
    string? response,
    string? error,
    int statusCode,
    AuditHttpSnapshot? http = null,
    CancellationToken ct = default)
  {
    if (!Guid.TryParse(id, out var guid)) return;

    var filter = Builders<AuditLog>.Filter.Eq(x => x.Id, AuditLogId.FromString(guid.ToString()));
    var update = Builders<AuditLog>.Update
      .Set(x => x.Response, AuditPayload.Sanitize(response))
      .Set(x => x.Result, AuditClassifier.ResultFromStatus(statusCode))
      .Set(x => x.StatusCode, (int?)statusCode);
    if (!string.IsNullOrEmpty(error))
      update = update.Set(x => x.Error, AuditPayload.Sanitize(error));
    if (http is not null)
      update = WithHttp(update, AuditLog.NormalizeHttp(http));

    await _collection.UpdateOneAsync(filter, update, cancellationToken: ct);
  }

  /// <summary>Grava so os campos do contexto HTTP que vieram preenchidos: o evento de
  /// dominio pode ja ter alvo proprio (ex.: user_updated) e um null nao deve apaga-lo.</summary>
  private static UpdateDefinition<AuditLog> WithHttp(UpdateDefinition<AuditLog> update, AuditHttpSnapshot http)
  {
    var u = Builders<AuditLog>.Update;
    var parts = new List<UpdateDefinition<AuditLog>> { update };
    void SetIf(string? value, System.Linq.Expressions.Expression<Func<AuditLog, string?>> field)
    {
      if (value is not null) parts.Add(u.Set(field, value));
    }

    SetIf(http.Method, x => x.Method);
    SetIf(http.Path, x => x.Path);
    SetIf(http.RouteTemplate, x => x.RouteTemplate);
    SetIf(http.QueryString, x => x.QueryString);
    SetIf(http.TargetType, x => x.TargetType);
    SetIf(http.TargetId, x => x.TargetId);
    SetIf(http.TargetLabel, x => x.TargetLabel);
    SetIf(http.OriginExecutionId, x => x.OriginExecutionId);
    SetIf(http.OriginIssueKey, x => x.OriginIssueKey);
    SetIf(http.OriginIssueTitle, x => x.OriginIssueTitle);
    if (http.DurationMs is { } duration) parts.Add(u.Set(x => x.DurationMs, (long?)duration));
    if (http.ActorRoles is { Count: > 0 } roles) parts.Add(u.Set(x => x.ActorRoles, roles.ToList()));
    return u.Combine(parts);
  }

  public async Task<AuditLog?> GetLatestByActionAndTargetEmailAsync(
    string action,
    string targetEmail,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(action) || string.IsNullOrWhiteSpace(targetEmail))
      return null;

    var builder = Builders<AuditLog>.Filter;
    var filter = builder.And(
      builder.Eq(x => x.Action, action.Trim()),
      builder.Eq(x => x.TargetEmail, targetEmail.Trim().ToLowerInvariant()));

    return await _collection
      .Find(filter)
      .SortByDescending(x => x.Timestamp)
      .FirstOrDefaultAsync(ct);
  }
}
