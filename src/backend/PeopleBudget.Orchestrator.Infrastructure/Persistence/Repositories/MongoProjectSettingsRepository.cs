using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Config de sistema por projeto em `project_settings` (1 doc/projeto).
/// Cada secao e gravada isoladamente via $set — salvar a estimativa nunca toca
/// em outras secoes (ex.: roi futuro). O indice unico em `projectId` (criado na
/// migration M089) garante o 1:1. Em insert (upsert), o `projectId` vem do
/// filtro e o `_id` proprio e definido via $setOnInsert.</summary>
public class MongoProjectSettingsRepository : IProjectSettingsRepository
{
  private readonly IMongoCollection<ProjectSettings> _collection;

  public MongoProjectSettingsRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<ProjectSettings>("project_settings");
  }

  public Task<ProjectSettings?> GetByProjectAsync(Guid projectId, CancellationToken ct = default)
    => _collection.Find(x => x.ProjectId == projectId).FirstOrDefaultAsync(ct)!;

  public Task UpsertEstimationAsync(Guid projectId, EstimationRule estimation, CancellationToken ct = default)
  {
    estimation.UpdatedAt = DateTime.UtcNow;
    var update = Builders<ProjectSettings>.Update
      .Set(x => x.Rule.Estimation, estimation)
      .SetOnInsert(x => x.Id, Guid.NewGuid());
    return _collection.UpdateOneAsync(
      x => x.ProjectId == projectId, update,
      new UpdateOptions { IsUpsert = true }, ct);
  }

  public Task UpsertProductDatabasesAsync(
    Guid projectId, IReadOnlyList<ProductDatabaseEnvironment> environments, CancellationToken ct = default)
  {
    var update = Builders<ProjectSettings>.Update
      .Set(x => x.ProductDatabases, environments.ToList())
      .SetOnInsert(x => x.Id, Guid.NewGuid());
    return _collection.UpdateOneAsync(
      x => x.ProjectId == projectId, update,
      new UpdateOptions { IsUpsert = true }, ct);
  }

  public Task UpsertRoiAsync(Guid projectId, RoiSettings roi, CancellationToken ct = default)
  {
    roi.UpdatedAt = DateTime.UtcNow;
    var update = Builders<ProjectSettings>.Update
      .Set(x => x.Roi, roi)
      .SetOnInsert(x => x.Id, Guid.NewGuid());
    return _collection.UpdateOneAsync(
      x => x.ProjectId == projectId, update,
      new UpdateOptions { IsUpsert = true }, ct);
  }
}
