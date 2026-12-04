using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Infrastructure.Events;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Events;

/// <summary>
/// Despacho de eventos de dominio, ponta a ponta: aggregate acumula -> dispatcher publica ->
/// handler recebe.
///
/// <para>Este teste existe porque o mecanismo passou meses parecendo pronto e nao rodando:
/// <c>AddDomainEvent</c> era chamado em 12 pontos e NINGUEM lia <c>DomainEvents</c> fora dos
/// testes de dominio — que verificavam a fila e davam a impressao de cobertura. Os eventos eram
/// acumulados e descartados junto com o aggregate.</para>
///
/// <para>Por isso o teste vai ate o handler pelo MediatR real, e nao ate a chamada do publisher.
/// Verificar que o dispatcher chamou <c>Publish</c> nao provaria que o invólucro generico foi
/// fechado no tipo concreto — que e exatamente onde o roteamento quebraria.</para>
/// </summary>
[Collection("DomainEventDispatch")]
public class DomainEventDispatchTests
{
  private sealed class AggregateFalso : IHasDomainEvents
  {
    private readonly List<IDomainEvent> _eventos = [];
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _eventos;
    public void ClearDomainEvents() => _eventos.Clear();
    public void Adicionar(IDomainEvent evento) => _eventos.Add(evento);
  }

  private sealed class EspiaoDeConclusao
    : INotificationHandler<DomainEventNotification<WorkflowCompletedEvent>>
  {
    public static readonly List<WorkflowCompletedEvent> Recebidos = [];

    public Task Handle(
      DomainEventNotification<WorkflowCompletedEvent> notification, CancellationToken ct)
    {
      Recebidos.Add(notification.DomainEvent);
      return Task.CompletedTask;
    }
  }

  private sealed class HandlerQueQuebra
    : INotificationHandler<DomainEventNotification<WorkflowStepCompletedEvent>>
  {
    public Task Handle(
      DomainEventNotification<WorkflowStepCompletedEvent> notification, CancellationToken ct)
      => throw new InvalidOperationException("assinante com defeito");
  }

  private static (MediatorDomainEventDispatcher Dispatcher, ServiceProvider Provider) Montar()
  {
    EspiaoDeConclusao.Recebidos.Clear();

    var services = new ServiceCollection();
    services.AddSingleton<INotificationHandler<DomainEventNotification<WorkflowCompletedEvent>>,
      EspiaoDeConclusao>();
    services.AddSingleton<INotificationHandler<DomainEventNotification<WorkflowStepCompletedEvent>>,
      HandlerQueQuebra>();
    services.AddSingleton<IMediator>(sp => new Mediator(sp));
    services.AddSingleton<IPublisher>(sp => sp.GetRequiredService<IMediator>());

    var provider = services.BuildServiceProvider();

    var dispatcher = new MediatorDomainEventDispatcher(
      provider.GetRequiredService<IPublisher>(),
      NullLogger<MediatorDomainEventDispatcher>.Instance);

    return (dispatcher, provider);
  }

  [Fact]
  public async Task OEventoChegaAoHandlerRegistradoParaOTipoConcreto()
  {
    var (dispatcher, provider) = Montar();
    using var _ = provider;

    var aggregate = new AggregateFalso();
    var projeto = Guid.NewGuid();
    var usuario = Guid.NewGuid();
    aggregate.Adicionar(new WorkflowCompletedEvent(
      Guid.NewGuid(), "Failed: build quebrou", 1.25m, projeto, usuario.ToString(), "RIC-253"));

    await dispatcher.DispatchAsync(aggregate);

    var recebido = Assert.Single(EspiaoDeConclusao.Recebidos);
    Assert.Equal("Failed: build quebrou", recebido.Status);
    Assert.Equal(projeto, recebido.ProjectId);
    Assert.Equal("RIC-253", recebido.Activity);
  }

  [Fact]
  public async Task AFilaEsvaziaDepoisDoDespacho()
  {
    var (dispatcher, provider) = Montar();
    using var _ = provider;

    var aggregate = new AggregateFalso();
    aggregate.Adicionar(new WorkflowCompletedEvent(Guid.NewGuid(), "Completed", 0m));

    await dispatcher.DispatchAsync(aggregate);

    Assert.Empty(aggregate.DomainEvents);
  }

  [Fact]
  public async Task DespacharDuasVezes_NaoRepublicaOMesmoEvento()
  {
    var (dispatcher, provider) = Montar();
    using var _ = provider;

    var aggregate = new AggregateFalso();
    aggregate.Adicionar(new WorkflowCompletedEvent(Guid.NewGuid(), "Completed", 0m));

    await dispatcher.DispatchAsync(aggregate);
    await dispatcher.DispatchAsync(aggregate);

    Assert.Single(EspiaoDeConclusao.Recebidos);
  }

  [Fact]
  public async Task AggregateSemEvento_NaoPublicaNada()
  {
    var (dispatcher, provider) = Montar();
    using var _ = provider;

    await dispatcher.DispatchAsync(new AggregateFalso());

    Assert.Empty(EspiaoDeConclusao.Recebidos);
  }

  [Fact]
  public async Task AssinanteQueQuebra_NaoDerrubaODespachoDosDemais()
  {
    var (dispatcher, provider) = Montar();
    using var _ = provider;

    var aggregate = new AggregateFalso();
    aggregate.Adicionar(new WorkflowStepCompletedEvent(Guid.NewGuid(), 1, "po", 10));
    aggregate.Adicionar(new WorkflowCompletedEvent(Guid.NewGuid(), "Completed", 0m));

    var excecao = await Record.ExceptionAsync(() => dispatcher.DispatchAsync(aggregate));

    Assert.Null(excecao);
    Assert.Single(EspiaoDeConclusao.Recebidos);
  }
}
