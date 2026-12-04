using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

/// <summary>
/// A lista de atividades le `Activity.LastExecution*`, nao a execucao. Quando
/// essa copia nao acompanha a execucao, cada tela mostra um status diferente
/// para a mesma atividade — o defeito que originou a RIC-118.
/// </summary>
public class ActivityExecutionSyncTests
{
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();

  private static Activity SampleActivity()
    => Activity.Create("DRH-1", "T", "d", "S", new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), null, Guid.NewGuid(), 3m);

  private static WorkflowExecution TrackingExecution(Guid activityId)
    => WorkflowExecution.RegisterTracking(new WorkflowId(Guid.NewGuid()), activityId, "DRH-1 - T", "basic", DateTime.UtcNow);

  [Fact]
  public async Task SyncAsync_QuandoExecucaoRejeitada_RefleteRejectedNaAtividade()
  {
    var activityId = Guid.NewGuid();
    var execution = TrackingExecution(activityId);
    execution.Reject("reprovado no gate");

    var activity = SampleActivity();
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);

    await new ActivityExecutionSync(_activities).SyncAsync(execution, CancellationToken.None);

    Assert.Equal(ExecutionStatusCatalog.RejectedId, activity.LastExecutionStatusId);
    Assert.Equal(execution.Id, activity.LastExecutionId);
    Assert.Equal(execution.CompletedAt, activity.LastExecutionCompletedAt);
    await _activities.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SyncAsync_SemActivityId_NaoTocaNoRepositorio()
  {
    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "S", "A", "c", new List<string>());

    await new ActivityExecutionSync(_activities).SyncAsync(execution, CancellationToken.None);

    await _activities.DidNotReceive().GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>());
    await _activities.DidNotReceive().UpdateAsync(Arg.Any<Activity>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SyncAsync_QuandoAtividadeNaoExisteMais_NaoQuebra()
  {
    var execution = TrackingExecution(Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns((Activity?)null);

    await new ActivityExecutionSync(_activities).SyncAsync(execution, CancellationToken.None);

    await _activities.DidNotReceive().UpdateAsync(Arg.Any<Activity>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public void Apply_LevaOwnerDaExecucaoComoExecutadoPor()
  {
    var owner = Guid.NewGuid();
    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "S", "A", "c", new List<string>(),
      ownerUserId: owner.ToString());
    var activity = SampleActivity();

    ActivityExecutionProjection.Apply(activity, execution);

    Assert.Equal(owner, activity.LastExecutedBy);
  }

  /// <summary>
  /// OwnerUserId e string e nem sempre carrega Guid (execucao de sistema grava
  /// identificador textual). Nesse caso o campo fica nulo em vez de estourar.
  /// </summary>
  [Fact]
  public void Apply_QuandoOwnerNaoEGuid_DeixaExecutadoPorNulo()
  {
    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "S", "A", "c", new List<string>(),
      ownerUserId: "orchestrator");
    var activity = SampleActivity();

    ActivityExecutionProjection.Apply(activity, execution);

    Assert.Null(activity.LastExecutedBy);
  }
}
