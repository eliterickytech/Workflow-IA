using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoWorkflowRepository : IWorkflowRepository
{
  private readonly IMongoCollection<Workflow> _collection;

  public MongoWorkflowRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Workflow>("workflows");
  }

  public async Task<Workflow?> GetByIdAsync(WorkflowId id, CancellationToken ct = default)
  {
    return await _collection
      .Find(w => w.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<Workflow?> FindOneAsync(ISpecification<Workflow> spec, CancellationToken ct = default)
  {
    var filter = Builders<Workflow>.Filter.Where(spec.ToExpression());
    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<Workflow>> FindAsync(ISpecification<Workflow> spec, CancellationToken ct = default)
  {
    var filter = Builders<Workflow>.Filter.Where(spec.ToExpression());
    return await _collection.Find(filter).ToListAsync(ct);
  }

  public async Task AddAsync(Workflow workflow, CancellationToken ct = default)
  {
    await _collection.InsertOneAsync(workflow, cancellationToken: ct);
  }

  public async Task UpdateAsync(Workflow workflow, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      w => w.Id == workflow.Id,
      workflow,
      new ReplaceOptions { IsUpsert = false },
      ct);
  }
}
