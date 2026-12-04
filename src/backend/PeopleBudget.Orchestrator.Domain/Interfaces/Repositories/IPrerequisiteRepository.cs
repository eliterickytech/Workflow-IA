using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Catalogo de pre-requisitos do preflight do desktop (collection
/// `prerequisites`). Somente leitura em runtime; a escrita vem por migracao/sync.</summary>
public interface IPrerequisiteRepository
{
  /// <summary>Lista os itens ativos, ordenados por <c>Order</c>.</summary>
  Task<IReadOnlyList<Prerequisite>> ListActiveAsync(CancellationToken ct = default);

  /// <summary>Itens ativos de uma natureza (Runtime na Fase 0, Cli na Fase 1).</summary>
  Task<IReadOnlyList<Prerequisite>> ListActiveByKindAsync(
    EPrerequisiteKind kind, CancellationToken ct = default);

  /// <summary>Item de CLI de um provider pelo alias (anthropic/openai/google/github).
  /// Null quando nao ha item cadastrado para o provider.</summary>
  Task<Prerequisite?> GetCliByProviderNameAsync(
    string providerName, CancellationToken ct = default);

  /// <summary>Item pela `key` estavel (ex.: `node-20`, `cli-copilot`). Null se ausente.</summary>
  Task<Prerequisite?> GetByKeyAsync(string key, CancellationToken ct = default);
}
