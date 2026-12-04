using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Cobre o decorator de tempo real: delega ao repo interno e dispara o notifier
// em Add/Update, com o evento correto e o resumo da execucao; falhas de
// notificacao sao engolidas; leituras apenas repassam.
public class RealtimeDispatchingExecutionRepositoryTests
{
  private readonly IWorkflowExecutionRepository _inner = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IRealtimeNotifier _notifier = Substitute.For<IRealtimeNotifier>();

  private RealtimeDispatchingExecutionRepository Build()
    => new(_inner, _notifier, Substitute.For<ILogger<RealtimeDispatchingExecutionRepository>>());

  private static WorkflowExecution NewExecution()
    => WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "S1", "DRH-1 - Titulo", "ctx", new List<string>());

  [Fact]
  public async Task Add_PersistsAndNotifiesExecutionStarted()
  {
    var execution = NewExecution();

    await Build().AddAsync(execution);

    await _inner.Received(1).AddAsync(execution, Arg.Any<CancellationToken>());
    await _notifier.Received(1).ExecutionChangedAsync(
      "ExecutionStarted",
      Arg.Is<ExecutionSummaryDto>(d => d.Id == execution.Id.ToString()),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_PersistsAndNotifiesExecutionChanged()
  {
    var execution = NewExecution();

    await Build().UpdateAsync(execution);

    await _inner.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
    await _notifier.Received(1).ExecutionChangedAsync(
      "ExecutionChanged",
      Arg.Is<ExecutionSummaryDto>(d => d.Id == execution.Id.ToString()),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Add_WhenNotifierThrows_DoesNotPropagateAndStillPersists()
  {
    var execution = NewExecution();
    _notifier
      .ExecutionChangedAsync(Arg.Any<string>(), Arg.Any<ExecutionSummaryDto>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException(new InvalidOperationException("falha no hub")));

    // Nao deve lancar: a persistencia ja ocorreu e a notificacao e best-effort.
    await Build().AddAsync(execution);

    await _inner.Received(1).AddAsync(execution, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetById_DelegatesToInner()
  {
    var execution = NewExecution();
    var id = Guid.NewGuid();
    _inner.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(execution);

    var result = await Build().GetByIdAsync(id);

    Assert.Same(execution, result);
    await _inner.Received(1).GetByIdAsync(id, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_DelegatesToInnerAndReturnsResult()
  {
    var execution = NewExecution();
    var expected = ((IReadOnlyList<WorkflowExecution>)new[] { execution }, 3);
    _inner.ListAsync(
        Arg.Any<EExecutionStatus?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<int>(), Arg.Any<int>(),
        Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(expected);

    var result = await Build().ListAsync(null, "wf", "iss", null, null, 2, 10, "owner", null);

    Assert.Equal(3, result.Total);
    Assert.Same(expected.Item1, result.Items);
    await _inner.Received(1).ListAsync(
      null, "wf", "iss", null, null, 2, 10, "owner", null, null, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetForMetrics_DelegatesToInner()
  {
    var execution = NewExecution();
    var list = (IReadOnlyList<WorkflowExecution>)new[] { execution };
    _inner.GetForMetricsAsync(
      Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<string?>(),
      Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(list);

    var from = DateTime.UtcNow.AddDays(-1);
    var to = DateTime.UtcNow;
    var squadActivities = new[] { Guid.NewGuid() };
    var projects = new[] { Guid.NewGuid() };
    var result = await Build().GetForMetricsAsync(from, to, "owner", squadActivities, projects);

    Assert.Same(list, result);
    await _inner.Received(1).GetForMetricsAsync(from, to, "owner", squadActivities, projects, Arg.Any<CancellationToken>());
  }
}
