using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoAccessRequestRepository : IAccessRequestRepository
{
  private readonly IMongoCollection<AccessRequestAggregate> _collection;

  public MongoAccessRequestRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<AccessRequestAggregate>("access_requests");
  }

  public async Task<AccessRequestAggregate?> GetByIdAsync(AccessRequestId id, CancellationToken ct = default)
    => await _collection.Find(r => r.Id == id).FirstOrDefaultAsync(ct);

  public async Task<AccessRequestAggregate?> GetPendingByEmailAndAreaAsync(
    string email, ProjectId areaId, CancellationToken ct = default)
  {
    var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
    return await _collection
      .Find(r => r.Email == normalized
                 && r.AreaId == areaId
                 && r.Status == EAccessRequestStatus.Pending)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<AccessRequestAggregate>> ListAsync(
    EAccessRequestStatus? status,
    IReadOnlyCollection<ProjectId>? areaIds,
    CancellationToken ct = default)
  {
    var builder = Builders<AccessRequestAggregate>.Filter;
    var filter = builder.Empty;

    if (status.HasValue)
      filter &= builder.Eq(r => r.Status, status.Value);

    if (areaIds is not null)
    {
      if (areaIds.Count == 0) return Array.Empty<AccessRequestAggregate>();
      filter &= builder.In(r => r.AreaId, areaIds);
    }

    return await _collection
      .Find(filter)
      .SortByDescending(r => r.CreatedAt)
      .ToListAsync(ct);
  }

  public async Task AddAsync(AccessRequestAggregate request, CancellationToken ct = default)
    => await _collection.InsertOneAsync(request, cancellationToken: ct);

  public async Task UpdateAsync(AccessRequestAggregate request, CancellationToken ct = default)
    => await _collection.ReplaceOneAsync(
         r => r.Id == request.Id, request, new ReplaceOptions { IsUpsert = false }, ct);
}
