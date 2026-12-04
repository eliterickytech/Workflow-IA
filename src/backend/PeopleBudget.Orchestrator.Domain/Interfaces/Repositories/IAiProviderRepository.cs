using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IAiProviderRepository
{
  Task<AiProvider?> GetByIdAsync(AiProviderId id, CancellationToken ct = default);
  Task<AiProvider?> GetDefaultAsync(CancellationToken ct = default);
  /// <summary>Lista os providers ativos (catalogo para a UI). Sem segredo — a
  /// chave nao vive mais no provider.</summary>
  Task<IReadOnlyList<AiProvider>> ListActiveAsync(CancellationToken ct = default);
  Task AddAsync(AiProvider provider, CancellationToken ct = default);
  Task UpdateAsync(AiProvider provider, CancellationToken ct = default);

  /// <summary>
  /// Retorna o preco de input (USD por 1M tokens) do modelo com o nome informado,
  /// procurando em todos os providers. Null se o modelo nao existe ou nao tem preco.
  /// </summary>
  Task<decimal?> GetModelInputCostPer1MUsdAsync(string modelName, CancellationToken ct = default);
}
