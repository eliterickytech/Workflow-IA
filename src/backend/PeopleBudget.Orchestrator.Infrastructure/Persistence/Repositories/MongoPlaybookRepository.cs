using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PlaybookAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Playbook.Playbook;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Colecao <c>playbooks</c>. Indices criados pela M034.</summary>
public class MongoPlaybookRepository : IPlaybookRepository
{
  private readonly IMongoCollection<PlaybookAggregate> _collection;

  public MongoPlaybookRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<PlaybookAggregate>("playbooks");
  }

  public Task<PlaybookAggregate?> GetByIdAsync(Guid id, CancellationToken ct = default)
    => _collection.Find(x => x.Id == id).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<PlaybookAggregate>> ListAsync(
    IReadOnlyCollection<Guid>? projectIds, bool? isActive = null, CancellationToken ct = default)
  {
    var builder = Builders<PlaybookAggregate>.Filter;
    var filter = builder.Empty;
    if (projectIds is not null)
      filter &= builder.In(x => x.ProjectId, projectIds.Select(p => (Guid?)p));
    if (isActive.HasValue)
      filter &= builder.Eq(x => x.IsActive, isActive.Value);

    return await _collection.Find(filter).SortByDescending(x => x.CreatedAt).ToListAsync(ct);
  }

  public async Task<bool> TitleExistsAsync(Guid projectId, string title, Guid? excludeId = null, CancellationToken ct = default)
  {
    var builder = Builders<PlaybookAggregate>.Filter;
    var filter = builder.Eq(x => x.ProjectId, (Guid?)projectId)
      & builder.Regex(x => x.Title, new BsonRegularExpression($"^{Regex.Escape(title.Trim())}$", "i"));
    if (excludeId.HasValue)
      filter &= builder.Ne(x => x.Id, excludeId.Value);

    return await _collection.Find(filter).Limit(1).CountDocumentsAsync(ct) > 0;
  }

  public Task AddAsync(PlaybookAggregate playbook, CancellationToken ct = default)
    => _collection.InsertOneAsync(playbook, cancellationToken: ct);

  public Task UpdateAsync(PlaybookAggregate playbook, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        x => x.Id == playbook.Id, playbook,
        new ReplaceOptions { IsUpsert = false }, ct);
}
