using MediatR;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Application.Models.Events;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Events;

/// <summary>
/// Publica os eventos acumulados num aggregate e limpa a lista.
///
/// <para>Ate a RIC-257 os eventos eram adicionados por <c>AddDomainEvent</c> e nunca
/// lidos por ninguem: entravam na colecao do <see cref="AggregateRoot{TId}"/> e eram
/// descartados no fim do request. Esta porta e o consumidor que faltava.</para>
/// </summary>
public interface IDomainEventDispatcher
{
  /// <summary>Publica os eventos do aggregate e chama <c>ClearDomainEvents</c>.
  /// Chamar DEPOIS de persistir: um handler que reage ao evento pode ler o
  /// aggregate de volta e precisa encontrar o estado ja gravado.</summary>
  Task DispatchAsync(IHasDomainEvents aggregate, CancellationToken ct = default);

  /// <summary>Versao para varios aggregates na mesma unidade de trabalho.</summary>
  Task DispatchAsync(
    IEnumerable<IHasDomainEvents> aggregates, CancellationToken ct = default);
}
