using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.TestCommon;

/// <summary>
/// Dispatcher inerte para os testes de repositorio, que verificam PERSISTENCIA e nao
/// publicacao de evento. Limpa a lista como o real faria, para o aggregate terminar o
/// teste no mesmo estado em que terminaria em producao.
///
/// <para>O comportamento de publicacao tem cobertura propria em
/// <c>MediatorDomainEventDispatcherTests</c>.</para>
///
/// <para>Vive no TestCommon porque o repositorio passou a exigir o dispatcher no construtor
/// e e montado a mao tanto nos testes de unidade quanto nos de integracao. Enquanto o duble era
/// <c>internal</c> em um projeto so, o outro nao enxergava nada — e os testes de integracao
/// ficaram para tras na mudanca de construtor, quebrando o build da develop em silencio.</para>
/// </summary>
public sealed class NoOpDomainEventDispatcher : IDomainEventDispatcher
{
  public Task DispatchAsync(IHasDomainEvents aggregate, CancellationToken ct = default)
  {
    aggregate.ClearDomainEvents();
    return Task.CompletedTask;
  }

  public Task DispatchAsync(
    IEnumerable<IHasDomainEvents> aggregates, CancellationToken ct = default)
  {
    foreach (var aggregate in aggregates) aggregate.ClearDomainEvents();
    return Task.CompletedTask;
  }
}
