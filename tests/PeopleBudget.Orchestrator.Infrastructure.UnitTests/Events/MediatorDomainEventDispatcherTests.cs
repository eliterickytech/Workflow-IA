using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Infrastructure.Events;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Events;

/// <summary>
/// Prova que o evento sai do aggregate e chega ao mediador. Ate a RIC-257 a cadeia
/// estava cortada: <c>AddDomainEvent</c> era chamado em 8 lugares e ninguem lia
/// <c>DomainEvents</c> — os eventos morriam na lista em memoria.
/// </summary>
public class MediatorDomainEventDispatcherTests
{
  private sealed record SampleEvent(string Payload) : IDomainEvent
  {
    public DateTime OccurredAt { get; } = new(2026, 8, 30, 12, 0, 0, DateTimeKind.Utc);
  }

  private sealed class SampleAggregate : AggregateRoot<Guid>
  {
    public SampleAggregate() => Id = Guid.NewGuid();
    public void Raise(string payload) => AddDomainEvent(new SampleEvent(payload));
  }

  private readonly IPublisher _publisher = Substitute.For<IPublisher>();
  private readonly ILogger<MediatorDomainEventDispatcher> _logger =
    Substitute.For<ILogger<MediatorDomainEventDispatcher>>();

  private MediatorDomainEventDispatcher Dispatcher() => new(_publisher, _logger);

  [Fact]
  public async Task Publica_o_evento_embrulhado_no_tipo_concreto()
  {
    var aggregate = new SampleAggregate();
    aggregate.Raise("ok");

    await Dispatcher().DispatchAsync(aggregate);

    await _publisher.Received(1).Publish(
      Arg.Is<INotification>(n => n is DomainEventNotification<SampleEvent>),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Preserva_o_evento_dentro_do_envelope()
  {
    var aggregate = new SampleAggregate();
    aggregate.Raise("carga-util");

    await Dispatcher().DispatchAsync(aggregate);

    await _publisher.Received(1).Publish(
      Arg.Is<INotification>(n =>
        ((DomainEventNotification<SampleEvent>)n).DomainEvent.Payload == "carga-util"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Limpa_a_lista_para_o_evento_nao_ser_publicado_duas_vezes()
  {
    var aggregate = new SampleAggregate();
    aggregate.Raise("um");

    var dispatcher = Dispatcher();
    await dispatcher.DispatchAsync(aggregate);
    await dispatcher.DispatchAsync(aggregate);

    Assert.Empty(aggregate.DomainEvents);
    await _publisher.Received(1).Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Publica_todos_os_eventos_acumulados()
  {
    var aggregate = new SampleAggregate();
    aggregate.Raise("a");
    aggregate.Raise("b");
    aggregate.Raise("c");

    await Dispatcher().DispatchAsync(aggregate);

    await _publisher.Received(3).Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Aggregate_sem_evento_nao_chama_o_mediador()
  {
    await Dispatcher().DispatchAsync(new SampleAggregate());

    await _publisher.DidNotReceive().Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>());
  }

  /// <summary>O evento e efeito colateral do que ja foi gravado. Se o handler quebrar,
  /// o dado persistido continua correto — propagar a excecao reverteria, no chamador,
  /// uma operacao que o banco ja aceitou.</summary>
  [Fact]
  public async Task Falha_de_handler_nao_derruba_a_operacao_ja_persistida()
  {
    _publisher
      .Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>())
      .Returns(_ => throw new InvalidOperationException("handler quebrou"));

    var aggregate = new SampleAggregate();
    aggregate.Raise("x");

    var exception = await Record.ExceptionAsync(() => Dispatcher().DispatchAsync(aggregate));

    Assert.Null(exception);
    Assert.Empty(aggregate.DomainEvents);
  }

  [Fact]
  public async Task Cancelamento_continua_propagando()
  {
    _publisher
      .Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>())
      .Returns(_ => throw new OperationCanceledException());

    var aggregate = new SampleAggregate();
    aggregate.Raise("x");

    await Assert.ThrowsAsync<OperationCanceledException>(
      () => Dispatcher().DispatchAsync(aggregate));
  }

  [Fact]
  public async Task Despacha_varios_aggregates_de_uma_vez()
  {
    var primeiro = new SampleAggregate();
    primeiro.Raise("1");
    var segundo = new SampleAggregate();
    segundo.Raise("2");

    await Dispatcher().DispatchAsync([primeiro, segundo]);

    await _publisher.Received(2).Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>());
    Assert.Empty(primeiro.DomainEvents);
    Assert.Empty(segundo.DomainEvents);
  }
}
