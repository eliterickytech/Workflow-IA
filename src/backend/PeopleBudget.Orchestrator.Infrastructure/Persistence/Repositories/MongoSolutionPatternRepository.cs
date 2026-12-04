using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using SolutionPatternAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.SolutionPattern.SolutionPattern;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Colecao <c>solution_patterns</c>. Indices criados pela M034.</summary>
public class MongoSolutionPatternRepository : ISolutionPatternRepository
{
  private readonly IMongoCollection<SolutionPatternAggregate> _collection;

  public MongoSolutionPatternRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<SolutionPatternAggregate>("solution_patterns");
  }

  public Task<SolutionPatternAggregate?> GetByIdAsync(Guid id, CancellationToken ct = default)
    => _collection.Find(x => x.Id == id).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<SolutionPatternAggregate>> ListAsync(
    IReadOnlyCollection<Guid>? projectIds, bool? isActive = null, CancellationToken ct = default)
  {
    var builder = Builders<SolutionPatternAggregate>.Filter;
    var filter = builder.Empty;
    if (projectIds is not null)
      filter &= builder.In(x => x.ProjectId, projectIds.Select(p => (Guid?)p));
    if (isActive.HasValue)
      filter &= builder.Eq(x => x.IsActive, isActive.Value);

    return await _collection.Find(filter).SortByDescending(x => x.CreatedAt).ToListAsync(ct);
  }

  public async Task<bool> TitleExistsAsync(Guid projectId, string title, Guid? excludeId = null, CancellationToken ct = default)
  {
    var builder = Builders<SolutionPatternAggregate>.Filter;
    var filter = builder.Eq(x => x.ProjectId, (Guid?)projectId)
      & builder.Regex(x => x.Title, new BsonRegularExpression($"^{Regex.Escape(title.Trim())}$", "i"));
    if (excludeId.HasValue)
      filter &= builder.Ne(x => x.Id, excludeId.Value);

    return await _collection.Find(filter).Limit(1).CountDocumentsAsync(ct) > 0;
  }

  public Task AddAsync(SolutionPatternAggregate pattern, CancellationToken ct = default)
    => _collection.InsertOneAsync(pattern, cancellationToken: ct);

  public Task UpdateAsync(SolutionPatternAggregate pattern, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
        x => x.Id == pattern.Id, pattern,
        new ReplaceOptions { IsUpsert = false }, ct);
}
