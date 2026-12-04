using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoSkillRepository : ISkillRepository
{
  private readonly IMongoCollection<Skill> _collection;

  public MongoSkillRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Skill>("skills");
  }

  public async Task<Skill?> GetByIdAsync(SkillId id, CancellationToken ct = default)
  {
    return await _collection
      .Find(s => s.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<Skill>> FindAsync(ISpecification<Skill> spec, CancellationToken ct = default)
  {
    var filter = Builders<Skill>.Filter.Where(spec.ToExpression());
    return await _collection.Find(filter).ToListAsync(ct);
  }

  public async Task AddAsync(Skill skill, CancellationToken ct = default)
  {
    await _collection.InsertOneAsync(skill, cancellationToken: ct);
  }

  public async Task UpdateAsync(Skill skill, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      s => s.Id == skill.Id,
      skill,
      new ReplaceOptions { IsUpsert = false },
      ct);
  }
}
