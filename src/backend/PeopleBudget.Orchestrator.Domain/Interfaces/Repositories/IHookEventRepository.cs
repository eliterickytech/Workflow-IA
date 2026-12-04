using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IHookEventRepository
{
  Task AddAsync(HookEvent ev, CancellationToken ct = default);

  /// <summary>Eventos criados a partir de `since` (janela do painel), mais recentes primeiro.</summary>
  /// <summary>Eventos desde <paramref name="since"/>; com <paramref name="projectId"/>, so os daquele projeto.</summary>
  Task<IReadOnlyList<HookEvent>> ListSinceAsync(DateTime since, Guid? projectId = null, CancellationToken ct = default);

  /// <summary>Eventos de uma execucao, em ordem cronologica (timeline).</summary>
  Task<IReadOnlyList<HookEvent>> ListByExecutionAsync(string executionId, CancellationToken ct = default);

  /// <summary>
  /// Eventos de um CONJUNTO de execucoes numa ida so ao banco (Painel Workflow: tempo dos
  /// hooks das ultimas atividades). Telemetria de tempo apenas: <c>Output</c> e <c>Error</c>
  /// voltam vazios para nao trafegar ate 4 KB por evento que ninguem le aqui. Conjunto
  /// vazio devolve lista vazia sem consultar.
  /// </summary>
  Task<IReadOnlyList<HookEvent>> ListByExecutionsAsync(IReadOnlyCollection<string> executionIds, CancellationToken ct = default);
}
