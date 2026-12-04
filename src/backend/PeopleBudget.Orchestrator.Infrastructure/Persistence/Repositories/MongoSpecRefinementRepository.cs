using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Refinamentos de ISSUE (Spec Assistant) em `spec_refinements`.
/// Upsert de documento inteiro: o rascunho pertence a UMA sessao de usuario,
/// sem escrita concorrente por design.</summary>
public class MongoSpecRefinementRepository : ISpecRefinementRepository
{
  private readonly IMongoCollection<SpecRefinement> _collection;

  public MongoSpecRefinementRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<SpecRefinement>("spec_refinements");
  }

  public Task<SpecRefinement?> GetByIdAsync(Guid id, CancellationToken ct = default)
    => _collection.Find(x => x.Id == id).FirstOrDefaultAsync(ct)!;

  public Task<SpecRefinement?> GetByIssueAsync(string issueKey, ESpecRefinementMode mode, CancellationToken ct = default)
    => _collection
      .Find(x => x.IssueKey == issueKey && x.Mode == mode && x.IsActive)
      .SortByDescending(x => x.UpdatedAt)
      .FirstOrDefaultAsync(ct)!;

  public Task<SpecRefinement?> GetByProjectIssueAsync(Guid projectId, string issueKey, ESpecRefinementMode mode, CancellationToken ct = default)
    => _collection.Find(x => x.ProjectId == projectId && x.IssueKey == issueKey && x.Mode == mode && x.IsActive)
      .SortByDescending(x => x.UpdatedAt).FirstOrDefaultAsync(ct)!;

  public async Task<IReadOnlyList<SpecRefinement>> ListByUserAsync(
    Guid userId,
    int limit = 20,
    bool includeInactive = false,
    Guid? projectId = null,
    IReadOnlyCollection<Guid>? squadScope = null,
    CancellationToken ct = default)
  {
    var b = Builders<SpecRefinement>.Filter;
    var filter = squadScope is null
      ? b.Eq(x => x.CreatedBy, userId)
      : b.In(x => x.SquadId, squadScope.Select(s => (Guid?)s));
    if (!includeInactive)
      filter = b.And(filter, b.Eq(x => x.IsActive, true));
    if (projectId is Guid pid)
      filter = b.And(filter, b.Eq(x => x.ProjectId, (Guid?)pid));

    return await _collection
      .Find(filter)
      .SortByDescending(x => x.UpdatedAt)
      .Limit(limit)
      .ToListAsync(ct);
  }

  public Task UpsertAsync(SpecRefinement refinement, CancellationToken ct = default)
  {
    refinement.UpdatedAt = DateTime.UtcNow;
    return _collection.ReplaceOneAsync(
      x => x.Id == refinement.Id, refinement,
      new ReplaceOptions { IsUpsert = true }, ct);
  }
}
