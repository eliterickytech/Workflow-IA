using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoAgentRepository : IAgentRepository
{
  private readonly IMongoCollection<Agent> _collection;
  private readonly IDomainEventDispatcher _events;

  public MongoAgentRepository(IMongoDatabase database, IDomainEventDispatcher events)
  {
    _collection = database.GetCollection<Agent>("agents");
    _events = events;
  }

  public async Task<Agent?> GetByIdAsync(AgentId id, CancellationToken ct = default)
  {
    return await _collection
      .Find(a => a.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<Agent>> FindAsync(ISpecification<Agent> spec, CancellationToken ct = default)
  {
    var filter = Builders<Agent>.Filter.Where(spec.ToExpression());
    return await _collection.Find(filter).ToListAsync(ct);
  }

  public async Task AddAsync(Agent agent, CancellationToken ct = default)
  {
    await _collection.InsertOneAsync(agent, cancellationToken: ct);
    await _events.DispatchAsync(agent, ct);
  }

  public async Task UpdateAsync(Agent agent, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      a => a.Id == agent.Id,
      agent,
      new ReplaceOptions { IsUpsert = false },
      ct);

    await _events.DispatchAsync(agent, ct);
  }
}
