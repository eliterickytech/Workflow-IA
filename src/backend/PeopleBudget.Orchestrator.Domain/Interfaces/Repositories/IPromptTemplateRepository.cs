using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IPromptTemplateRepository
{
  Task<IReadOnlyList<PromptTemplate>> ListActiveAsync(CancellationToken ct = default);
  Task<PromptTemplate?> GetByIdAsync(PromptTemplateId id, CancellationToken ct = default);
  Task<PromptTemplate?> GetByNameAsync(string name, CancellationToken ct = default);
  Task AddAsync(PromptTemplate template, CancellationToken ct = default);
  Task UpdateAsync(PromptTemplate template, CancellationToken ct = default);
}
