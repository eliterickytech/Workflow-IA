using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using DomainAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Domain.Domain;
using DomainUrlEntity = PeopleBudget.Orchestrator.Domain.Aggregates.Domain.DomainUrl;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoDomainRepository : IDomainRepository
{
  private readonly IMongoCollection<DomainAggregate> _collection;

  public MongoDomainRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<DomainAggregate>("domains");
  }

  public async Task<DomainAggregate?> GetByIdAsync(DomainId id, CancellationToken ct = default)
  {
    return await _collection
      .Find(d => d.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<DomainAggregate?> GetByProjectIdAsync(ProjectId projectId, CancellationToken ct = default)
  {
    var filter = Builders<DomainAggregate>.Filter.Eq(d => d.ProjectId, projectId);
    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task<DomainAggregate?> ResolveByUrlAsync(string url, CancellationToken ct = default)
  {
    var normalized = DomainUrlEntity.Normalize(url);

    var elemMatch = Builders<DomainUrlEntity>.Filter.And(
      Builders<DomainUrlEntity>.Filter.Eq(u => u.Url, normalized),
      Builders<DomainUrlEntity>.Filter.Eq(u => u.IsActive, true));

    var filter = Builders<DomainAggregate>.Filter.ElemMatch("urls", elemMatch);

    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task AddAsync(DomainAggregate domain, CancellationToken ct = default)
  {
    await _collection.InsertOneAsync(domain, cancellationToken: ct);
  }

  public async Task UpdateAsync(DomainAggregate domain, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      d => d.Id == domain.Id,
      domain,
      new ReplaceOptions { IsUpsert = false },
      ct);
  }
}
