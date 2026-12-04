using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

// Cobre os handlers de ciclo de vida da execucao (Complete/Fail/RecordHook):
// sincronizacao da Activity, auditoria, notificacao, truncamento e guardas.
public class TrackingLifecycleHandlersTests
{
  private readonly IWorkflowExecutionRepository _repo = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IActivityRepository _activityRepo = Substitute.For<IActivityRepository>();
  private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();
  private readonly IHookEventRepository _hookEventRepo = Substitute.For<IHookEventRepository>();
  private readonly INotificationService _notifications = Substitute.For<INotificationService>();
  private readonly ILogger<TrackingLifecycleHandlers> _logger = Substitute.For<ILogger<TrackingLifecycleHandlers>>();

  private readonly ISender _sender = Substitute.For<ISender>();

  private TrackingLifecycleHandlers NewHandler()
    => new(_repo, _activityRepo, _auditLog, _hookEventRepo,
      _notifications, _sender, _logger);

  private static WorkflowExecution TrackingExecution(Guid? activityId = null)
    => WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), activityId ?? Guid.NewGuid(), "DRH-1 - Titulo", "basic", DateTime.UtcNow);

  private void StubExecution(WorkflowExecution execution)
    => _repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);

  private static Activity SampleActivity()
    => Activity.Create("DRH-1", "T", "d", "S", new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), null, Guid.NewGuid(), 3m);

  // ---- CompleteExecution ----

  [Fact]
  public async Task Complete_WithEndedAtAndVerdict_CompletesAndAudits()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    var dto = await handler.Handle(
      new CompleteExecutionCommand(execution.Id, DateTime.UtcNow, "ENTREGUE"), CancellationToken.None);

    Assert.Equal("Completed", dto.Status);
    Assert.Equal("ENTREGUE", dto.FinalVerdict);
    Assert.NotNull(dto.CompletedAt);
    await _auditLog.Received(1).RecordAsync(
      AuditAction.WorkflowActivityCompleted, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Complete_TriggersArtifactsSync_ForActivityIssue()
  {
    var activity = SampleActivity();
    var execution = TrackingExecution(activity.Id.Value);
    StubExecution(execution);
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);

    await NewHandler().Handle(new CompleteExecutionCommand(execution.Id), CancellationToken.None);

    await _sender.Received(1).Send(
      Arg.Is<PeopleBudget.Orchestrator.Application.Commands.CatalogSync.SyncActivityArtifactsCommand>(
        c => c.Issue == activity.Code && c.Scope.ProjectId == activity.ProjectId),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Complete_ArtifactsSyncFailure_DoesNotBreakTracking()
  {
    var activity = SampleActivity();
    var execution = TrackingExecution(activity.Id.Value);
    StubExecution(execution);
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _sender.Send(
        Arg.Any<PeopleBudget.Orchestrator.Application.Commands.CatalogSync.SyncActivityArtifactsCommand>(),
        Arg.Any<CancellationToken>())
      .Returns<Task<PeopleBudget.Orchestrator.Application.Commands.CatalogSync.ActivityArtifactsSyncResult>>(
        _ => throw new InvalidOperationException("sync quebrado"));

    var dto = await NewHandler().Handle(new CompleteExecutionCommand(execution.Id), CancellationToken.None);

    Assert.Equal("Completed", dto.Status);
  }
  [Fact]
  public async Task Complete_WithoutEndedAt_UsesUtcNow()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    var dto = await handler.Handle(new CompleteExecutionCommand(execution.Id), CancellationToken.None);

    Assert.Equal("Completed", dto.Status);
    Assert.NotNull(dto.CompletedAt);
  }

  [Fact]
  public async Task Complete_NotifiesActivityOwnerWithSuccess()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var activity = SampleActivity();
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    var handler = NewHandler();

    await handler.Handle(
      new CompleteExecutionCommand(execution.Id, DateTime.UtcNow, "ENTREGUE"), CancellationToken.None);

    await _notifications.Received(1).NotifyAsync(
      activity.CreatedBy, activity.ProjectId, Arg.Any<string>(), Arg.Any<string>(),
      ENotificationCategory.Success, Arg.Any<CancellationToken>());
  }

  // ---- FailExecution ----

  [Fact]
  public async Task Fail_WhenReasonBlank_ThrowsArgumentException()
  {
    var handler = NewHandler();

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(new FailExecutionCommand(Guid.NewGuid(), "  "), CancellationToken.None));
  }

  [Fact]
  public async Task Fail_WithReason_FailsAndAudits()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    var dto = await handler.Handle(
      new FailExecutionCommand(execution.Id, "boom", DateTime.UtcNow, "BLOQUEADO"), CancellationToken.None);

    Assert.Equal("Failed", dto.Status);
    Assert.Equal("boom", dto.FailureReason);
    Assert.Equal("BLOQUEADO", dto.FinalVerdict);
    await _auditLog.Received(1).RecordAsync(
      AuditAction.WorkflowActivityFailed, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Fail_NotifiesActivityOwnerWithError()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var activity = SampleActivity();
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    var handler = NewHandler();

    await handler.Handle(
      new FailExecutionCommand(execution.Id, "boom", DateTime.UtcNow, null), CancellationToken.None);

    await _notifications.Received(1).NotifyAsync(
      activity.CreatedBy, activity.ProjectId, Arg.Any<string>(), Arg.Any<string>(),
      ENotificationCategory.Error, Arg.Any<CancellationToken>());
  }

  // ---- RecordHookEvent ----

  [Fact]
  public async Task RecordHook_WhenHookNameBlank_ThrowsArgumentException()
  {
    var handler = NewHandler();

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(new RecordHookEventCommand(Guid.NewGuid(), " ", "ok"), CancellationToken.None));
  }

  [Fact]
  public async Task RecordHook_WhenStatusBlank_ThrowsArgumentException()
  {
    var handler = NewHandler();

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(new RecordHookEventCommand(Guid.NewGuid(), "file_scope", " "), CancellationToken.None));
  }

  [Fact]
  public async Task RecordHook_WithLongOutput_TruncatesTrimsAndAddsAction()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    var dto = await handler.Handle(
      new RecordHookEventCommand(execution.Id, " file_scope_guard ", " block ", new string('x', 2500), new string('e', 3000)),
      CancellationToken.None);

    var action = Assert.Single(dto.Actions);
    Assert.Equal("Hook", action.ActionType);
    Assert.Equal("file_scope_guard", action.Target);
    Assert.Equal("block", action.Status);
    Assert.Equal(2000, action.Output!.Length);
    Assert.Equal(2000, action.Error!.Length);
    await _repo.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RecordHook_WithNullOutput_KeepsNullOutputAndError()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    var dto = await handler.Handle(
      new RecordHookEventCommand(execution.Id, "commit_no_verify", "warn"), CancellationToken.None);

    var action = Assert.Single(dto.Actions);
    Assert.Null(action.Output);
    Assert.Null(action.Error);
  }

  /// <summary>Hook "ok" dispara a cada tool call: vai so para hook_events, sem regravar a execucao
  /// (o documento crescia sem limite e cada disparo estourava o timeout).</summary>
  [Fact]
  public async Task RecordHook_Ok_NaoRegravaAExecucao_SoTelemetria()
  {
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    var dto = await handler.Handle(
      new RecordHookEventCommand(execution.Id, "file_scope_guard", " OK "), CancellationToken.None);

    Assert.Empty(dto.Actions);
    await _repo.DidNotReceive().UpdateAsync(Arg.Any<Domain.Aggregates.Workflow.WorkflowExecution>(), Arg.Any<CancellationToken>());
    await _hookEventRepo.Received(1).AddAsync(
      Arg.Is<Domain.Aggregates.Hooks.HookEvent>(h => h.HookName == "file_scope_guard" && h.Status == "ok"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RecordHook_AlsoWritesToHookEventsCollection_DoubleWrite()
  {
    // RIC-51/HOOKS-2: alem do ExecutionActionResult embutido, o evento vai para a
    // colecao propria hook_events (habilita o painel agregado sem varrer a execucao).
    var execution = TrackingExecution();
    StubExecution(execution);
    var handler = NewHandler();

    await handler.Handle(
      new RecordHookEventCommand(execution.Id, "commit_no_verify_enforcer", "block", "blocked"),
      CancellationToken.None);

    await _hookEventRepo.Received(1).AddAsync(
      Arg.Is<Domain.Aggregates.Hooks.HookEvent>(h =>
        h.HookName == "commit_no_verify_enforcer"
        && h.Status == "block"
        && h.ExecutionId == execution.Id.ToString()),
      Arg.Any<CancellationToken>());
  }
}
