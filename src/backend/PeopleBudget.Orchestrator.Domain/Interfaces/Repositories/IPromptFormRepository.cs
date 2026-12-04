using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Acesso a FORMA do prompt de agente (RIC-213).</summary>
public interface IPromptFormRepository
{
  Task<PromptForm?> GetByIdAsync(PromptFormId id, CancellationToken ct = default);

  Task<PromptForm?> GetByNameAsync(string name, CancellationToken ct = default);

  Task<IReadOnlyList<PromptForm>> ListActiveAsync(CancellationToken ct = default);

  Task AddAsync(PromptForm form, CancellationToken ct = default);

  Task UpdateAsync(PromptForm form, CancellationToken ct = default);
}
