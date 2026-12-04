using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IWorkflowRepository
{
  Task<Workflow?> GetByIdAsync(WorkflowId id, CancellationToken ct = default);
  Task<Workflow?> FindOneAsync(ISpecification<Workflow> spec, CancellationToken ct = default);
  Task<IReadOnlyList<Workflow>> FindAsync(ISpecification<Workflow> spec, CancellationToken ct = default);
  Task AddAsync(Workflow workflow, CancellationToken ct = default);
  Task UpdateAsync(Workflow workflow, CancellationToken ct = default);
}
