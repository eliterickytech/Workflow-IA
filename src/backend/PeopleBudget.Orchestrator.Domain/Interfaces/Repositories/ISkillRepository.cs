using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface ISkillRepository
{
  Task<Skill?> GetByIdAsync(SkillId id, CancellationToken ct = default);
  Task<IReadOnlyList<Skill>> FindAsync(ISpecification<Skill> spec, CancellationToken ct = default);
  Task AddAsync(Skill skill, CancellationToken ct = default);
  Task UpdateAsync(Skill skill, CancellationToken ct = default);
}
