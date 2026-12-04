using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Infrastructure.Events;

/// <summary>
/// Publica eventos de dominio pelo MediatR, embrulhando cada um em
/// <see cref="DomainEventNotification{TEvent}"/>.
///
/// <para>O envelope generico e fechado por reflexao porque o tipo concreto do evento
/// so se conhece em tempo de execucao: a lista do aggregate e de <c>IDomainEvent</c>,
/// e publicar como a interface faria o MediatR procurar
/// <c>INotificationHandler&lt;DomainEventNotification&lt;IDomainEvent&gt;&gt;</c>, que
/// nenhum handler implementa. Fechar pelo tipo real e o que entrega o evento ao
/// handler certo.</para>
/// </summary>
public sealed class MediatorDomainEventDispatcher : IDomainEventDispatcher
{
  private readonly IPublisher _publisher;
  private readonly ILogger<MediatorDomainEventDispatcher> _logger;

  public MediatorDomainEventDispatcher(
    IPublisher publisher, ILogger<MediatorDomainEventDispatcher> logger)
  {
    _publisher = publisher;
    _logger = logger;
  }

  public Task DispatchAsync(IHasDomainEvents aggregate, CancellationToken ct = default)
    => DispatchAsync([aggregate], ct);

  public async Task DispatchAsync(
    IEnumerable<IHasDomainEvents> aggregates, CancellationToken ct = default)
  {
    foreach (var aggregate in aggregates)
    {
      if (aggregate.DomainEvents.Count == 0) continue;

      var events = aggregate.DomainEvents.ToArray();
      aggregate.ClearDomainEvents();

      foreach (var domainEvent in events)
      {
        await PublishAsync(domainEvent, ct);
      }
    }
  }

  /// <summary>Falha de handler nao derruba a operacao que ja foi persistida. O evento
  /// e efeito colateral: se a notificacao quebrar, o dado gravado continua correto e o
  /// erro vira log, nao rollback de algo que ja esta no banco.</summary>
  private async Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct)
  {
    var envelopeType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
    var envelope = (INotification)Activator.CreateInstance(envelopeType, domainEvent)!;

    try
    {
      await _publisher.Publish(envelope, ct);
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogError(
        ex,
        "Falha ao publicar evento de dominio {EventType}; a operacao persistida nao foi revertida.",
        domainEvent.GetType().Name);
    }
  }
}
