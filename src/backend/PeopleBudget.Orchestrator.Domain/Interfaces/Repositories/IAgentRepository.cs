using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IAgentRepository
{
  Task<Agent?> GetByIdAsync(AgentId id, CancellationToken ct = default);
  Task<IReadOnlyList<Agent>> FindAsync(ISpecification<Agent> spec, CancellationToken ct = default);
  Task AddAsync(Agent agent, CancellationToken ct = default);
  Task UpdateAsync(Agent agent, CancellationToken ct = default);
}
