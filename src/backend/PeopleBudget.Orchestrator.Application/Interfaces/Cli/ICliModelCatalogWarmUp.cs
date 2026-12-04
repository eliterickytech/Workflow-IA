using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Aquece o <see cref="ICliModelValidationCache"/> com os pares (CLI, modelo) que a
/// execucao de fato usa. Roda no start do worker, UMA vez, fora do caminho de qualquer
/// disparo.
/// </summary>
public interface ICliModelCatalogWarmUp
{
  /// <summary>Sonda os pares do catalogo e devolve quantos foram sondados.</summary>
  Task<int> WarmUpAsync(CancellationToken ct = default);
}
