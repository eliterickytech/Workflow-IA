using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoProjectRepository : IProjectRepository
{
  private readonly IMongoCollection<Project> _collection;

  public MongoProjectRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Project>("projects");
  }

  public async Task<Project?> GetByIdAsync(ProjectId id, CancellationToken ct = default)
  {
    return await _collection
      .Find(p => p.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<Project?> GetBySlugAsync(string slug, CancellationToken ct = default)
  {
    return await _collection
      .Find(p => p.Slug == slug && p.IsActive)
      .FirstOrDefaultAsync(ct);
  }

  /// <summary>Lookup case-insensitive por Name. Usado pelos hooks Python
  /// (track_activity.py) onde o operador envia `--project-name HR-PEOPLEBUDGET`
  /// e o handler resolve para ProjectId.</summary>
  public async Task<Project?> GetByNameAsync(string name, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(name)) return null;
    var trimmed = name.Trim();
    var filter = MongoDB.Driver.Builders<Project>.Filter.And(
      MongoDB.Driver.Builders<Project>.Filter.Regex(
        p => p.Name,
        new MongoDB.Bson.BsonRegularExpression($"^{System.Text.RegularExpressions.Regex.Escape(trimmed)}$", "i")),
      MongoDB.Driver.Builders<Project>.Filter.Eq(p => p.IsActive, true));
    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task<Project?> GetBySubProjectIdAsync(SubProjectId subProjectId, CancellationToken ct = default)
  {
    var filter = Builders<Project>.Filter.ElemMatch(
      "subProjects",
      Builders<SubProject>.Filter.Eq(s => s.Id, subProjectId));
    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<Project>> GetAllAsync(CancellationToken ct = default)
  {
    return await _collection
      .Find(_ => true)
      .ToListAsync(ct);
  }

  public async Task AddAsync(Project project, CancellationToken ct = default)
  {
    await _collection.InsertOneAsync(project, cancellationToken: ct);
  }

  public async Task UpdateAsync(Project project, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      p => p.Id == project.Id,
      project,
      new ReplaceOptions { IsUpsert = false },
      ct);
  }
}
