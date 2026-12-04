using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Commands.Executions.Gates;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions.Gates;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

// Cobre os gates de execucao: idempotencia do request, ligacao ao step atual,
// veredito (rejeitado transiciona a execucao; aprovado apenas sincroniza),
// sincronizacao condicional da Activity, notificacao realtime e queries.
public class ExecutionGateHandlersTests
{
  private readonly IExecutionGateRepository _gates = Substitute.For<IExecutionGateRepository>();
  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly IGateNotifier _notifier = Substitute.For<IGateNotifier>();

  [Theory]
  [InlineData("approved", 5)]
  [InlineData("adjust", 4)]
  public async Task LegacyEndedDeveloperIsResumedWithoutCreatingAnotherExecution(string decision, int next)
  {
    var workflow = Workflow.Create("Basico Backend", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    workflow.AddStep(AgentId.CreateNew(), "CodeReviewer", 5);
    workflow.RequireHumanHandoffs();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-1", []);
    var id = execution.Id;
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    execution.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 4, 400, 0m, "MongoDB pendente", EStepVerdict.Blocked);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    execution.AwaitApproval("Aguardando decisao humana", 4);
    var gate = ExecutionGate.Request(id, null, "step-4", "Parecer pendente", "runtime", 4);
    var workflows = Substitute.For<IWorkflowRepository>();
    workflows.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    _gates.GetByIdAsync(gate.Id, Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier, workflows);
    var actor = Guid.NewGuid();
    await handler.Handle(new(gate.Id, decision, "Decisao do usuario", actor), default);
    Assert.Equal(id, execution.Id);
    Assert.Equal(new[] { next }, execution.AwaitingStepOrders);
    Assert.Equal(run.Id, Assert.Single(execution.StepRuns).Id);
    Assert.Equal(400, execution.TotalTokens);
    Assert.Equal(EExecutionStatus.Pending, execution.Status);
    Assert.False(execution.ApprovalBypassed);
    await Assert.ThrowsAsync<DomainException>(() => handler.Handle(new(gate.Id, decision, "Repetido", actor), default));
    await _executions.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
    await _executions.DidNotReceive().AddAsync(Arg.Any<WorkflowExecution>(), Arg.Any<CancellationToken>());
  }

  private static WorkflowExecution TrackingExecution(Guid activityId)
    => WorkflowExecution.RegisterTracking(new WorkflowId(Guid.NewGuid()), activityId, "DRH-1 - T", "basic", DateTime.UtcNow);

  private static WorkflowExecution PlainExecution()
    => WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "S", "A", "c", new List<string>());

  private static ExecutionGate NewGate(Guid execId, Guid? activityId = null)
    => ExecutionGate.Request(execId, activityId, "mesa-redonda", "{}", "requester");

  /// <summary>Execucao conduzida pelo BACKEND parada num gate — o cenario que a
  /// RIC-209 passou a atender pelo mesmo endpoint do modelo conduzido por CLI.</summary>
  private static WorkflowExecution AwaitingApprovalExecution(Guid activityId)
  {
    var execution = WorkflowExecution.Enqueue(
      new WorkflowId(Guid.NewGuid()), "S", "DRH-1 - T", "c", ["backend"], activityId: activityId);
    execution.TryClaim("worker-1", DateTime.UtcNow);
    execution.AwaitApproval("Step 2 requires approval before continuing.");
    return execution;
  }

  private static Activity SampleActivity()
    => Activity.Create("DRH-1", "T", "d", "S", new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), null, Guid.NewGuid(), 3m);

  // ---- RequestExecutionGateCommandHandler ----

  [Fact]
  public async Task RequestGate_WhenActiveGateExists_ReturnsExistingWithoutAdding()
  {
    var existing = NewGate(Guid.NewGuid(), Guid.NewGuid());
    _gates.GetActiveAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(existing);
    var handler = new RequestExecutionGateCommandHandler(_gates, _executions, _notifier);

    var dto = await handler.Handle(
      new RequestExecutionGateCommand(existing.ExecutionId, "mesa-redonda", null, "user"), CancellationToken.None);

    Assert.Equal(existing.Id.ToString(), dto.Id);
    await _gates.DidNotReceive().AddAsync(Arg.Any<ExecutionGate>(), Arg.Any<CancellationToken>());
    await _notifier.DidNotReceive().GatePendingAsync(Arg.Any<ExecutionGateDto>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RequestGate_NewGate_CreatesNotifiesAndLinksOpenStepOrder()
  {
    var execution = PlainExecution();
    execution.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 2); // run aberto
    _gates.GetActiveAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((ExecutionGate?)null);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new RequestExecutionGateCommandHandler(_gates, _executions, _notifier);

    var dto = await handler.Handle(
      new RequestExecutionGateCommand(execution.Id, "po-final", "{}", "hook"), CancellationToken.None);

    Assert.Equal("po-final", dto.GateName);
    Assert.Equal(2, dto.StepOrder);
    await _gates.Received(1).AddAsync(Arg.Any<ExecutionGate>(), Arg.Any<CancellationToken>());
    await _notifier.Received(1).GatePendingAsync(Arg.Any<ExecutionGateDto>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RequestGate_NewGateAllRunsClosed_UsesLastStartedStepOrder()
  {
    var execution = PlainExecution();
    var run = execution.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 3);
    execution.EndStepRun(run.AgentId, "ExpertDeveloper", 3, DateTime.UtcNow);
    _gates.GetActiveAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((ExecutionGate?)null);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new RequestExecutionGateCommandHandler(_gates, _executions, _notifier);

    var dto = await handler.Handle(
      new RequestExecutionGateCommand(execution.Id, "gate", null, null), CancellationToken.None);

    // Sem run aberto -> usa a ordem do ultimo run iniciado.
    Assert.Equal(3, dto.StepOrder);
  }

  [Fact]
  public async Task RequestGate_NewGateNoStepRuns_LeavesStepOrderNull()
  {
    var execution = PlainExecution();
    _gates.GetActiveAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((ExecutionGate?)null);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new RequestExecutionGateCommandHandler(_gates, _executions, _notifier);

    var dto = await handler.Handle(
      new RequestExecutionGateCommand(execution.Id, "gate", null, null), CancellationToken.None);

    Assert.Null(dto.StepOrder);
  }

  [Fact]
  public async Task RequestGate_WhenExecutionMissing_ThrowsDomainException()
  {
    _gates.GetActiveAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((ExecutionGate?)null);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecution?)null);
    var handler = new RequestExecutionGateCommandHandler(_gates, _executions, _notifier);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new RequestExecutionGateCommand(Guid.NewGuid(), "gate", null, null), CancellationToken.None));
  }

  // ---- DecideExecutionGateCommandHandler ----

  [Fact]
  public async Task DecideGate_WhenRejected_RejectsExecutionAndSyncs()
  {
    var activityId = Guid.NewGuid();
    var execution = TrackingExecution(activityId);
    var gate = NewGate(execution.Id, activityId);
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var activity = SampleActivity();
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    var dto = await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "rejected", "nao aprovado", Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("rejected", dto.Verdict);
    Assert.Equal("Decided", dto.Status);
    await _executions.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
    await _activities.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
    await _notifier.Received(1).GateDecidedAsync(Arg.Any<ExecutionGateDto>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DecideGate_WhenApproved_DoesNotRejectButSyncs()
  {
    var activityId = Guid.NewGuid();
    var execution = TrackingExecution(activityId);
    var gate = NewGate(execution.Id, activityId);
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(SampleActivity());
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    var dto = await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "approved", null, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("approved", dto.Verdict);
    // Aprovado nao rejeita a execucao, mas ainda sincroniza a Activity.
    await _executions.DidNotReceive().UpdateAsync(Arg.Any<WorkflowExecution>(), Arg.Any<CancellationToken>());
    await _activities.Received(1).UpdateAsync(Arg.Any<Activity>(), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-209: com o MAF criando gate ao pausar, aprovar pelo endpoint de
  /// gate precisa RETOMAR a execucao — antes era no-op e a execucao ficava parada
  /// para sempre, porque quem reagia era o harness da CLI em polling.</summary>
  [Fact]
  public async Task DecideGate_WhenApprovedAndAwaitingApproval_RequeuesForWorker()
  {
    var activityId = Guid.NewGuid();
    var execution = AwaitingApprovalExecution(activityId);
    var gate = NewGate(execution.Id, activityId);
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(SampleActivity());
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "approved", "pode seguir", Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(EExecutionStatus.Pending, execution.Status);
    Assert.True(execution.IsQueued);
    Assert.True(execution.ApprovalBypassed);
    await _executions.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  /// <summary>"Ajustar" REEXECUTA o step com a orientacao do usuario: diferente de
  /// aprovar, nao concede bypass — senao o step seria pulado em vez de refeito.</summary>
  [Fact]
  public async Task DecideGate_WhenAdjust_RequeuesWithFeedbackAndWithoutBypass()
  {
    var activityId = Guid.NewGuid();
    var execution = AwaitingApprovalExecution(activityId);
    var gate = NewGate(execution.Id, activityId);
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(SampleActivity());
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "adjust", "inclua o teste de borda", Guid.NewGuid()),
      CancellationToken.None);

    Assert.Equal(EExecutionStatus.Pending, execution.Status);
    Assert.True(execution.IsQueued);
    Assert.False(execution.ApprovalBypassed);
    Assert.Equal("inclua o teste de borda", execution.ApprovalFeedback);
  }

  [Fact]
  public async Task DecideGate_WhenExecutionMissing_SkipsExecutionAndSync()
  {
    var gate = NewGate(Guid.NewGuid(), Guid.NewGuid());
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecution?)null);
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    var dto = await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "approved", null, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Decided", dto.Status);
    await _executions.DidNotReceive().UpdateAsync(Arg.Any<WorkflowExecution>(), Arg.Any<CancellationToken>());
    await _activities.DidNotReceive().GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>());
    await _notifier.Received(1).GateDecidedAsync(Arg.Any<ExecutionGateDto>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DecideGate_WhenExecutionHasNoActivity_SkipsActivitySync()
  {
    var execution = PlainExecution(); // sem ActivityId
    var gate = NewGate(execution.Id);
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    var dto = await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "approved", null, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Decided", dto.Status);
    await _activities.DidNotReceive().GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>());
    await _notifier.Received(1).GateDecidedAsync(Arg.Any<ExecutionGateDto>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DecideGate_WhenGateMissing_ThrowsDomainException()
  {
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ExecutionGate?)null);
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DecideExecutionGateCommand(Guid.NewGuid(), "approved", null, Guid.NewGuid()), CancellationToken.None));
  }

  [Theory]
  [InlineData("maybe")]
  [InlineData("")]
  [InlineData("ENTREGUE")]
  public async Task DecideGate_WhenVerdictUnknown_ThrowsDomainException(string verdict)
  {
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DecideExecutionGateCommand(Guid.NewGuid(), verdict, "x", Guid.NewGuid()), CancellationToken.None));
    await _gates.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DecideGate_WhenAdjustWithoutComment_ThrowsDomainException()
  {
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DecideExecutionGateCommand(Guid.NewGuid(), "adjust", "   ", Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task DecideGate_WhenAdjustWithComment_DecidesWithoutRejecting()
  {
    var execution = PlainExecution();
    var gate = NewGate(execution.Id);
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new DecideExecutionGateCommandHandler(_gates, _executions, new ActivityExecutionSync(_activities), _notifier);

    var dto = await handler.Handle(
      new DecideExecutionGateCommand(gate.Id, "adjust", "ajustar o titulo", Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("adjust", dto.Verdict);
    Assert.Equal("Decided", dto.Status);
    await _executions.DidNotReceive().UpdateAsync(Arg.Any<WorkflowExecution>(), Arg.Any<CancellationToken>());
  }

  // ---- Gate queries ----

  [Fact]
  public async Task ListGatesByExecution_MapsToDtos()
  {
    IReadOnlyList<ExecutionGate> gates = new List<ExecutionGate> { NewGate(Guid.NewGuid()), NewGate(Guid.NewGuid()) };
    _gates.ListByExecutionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gates);
    var handler = new ListGatesByExecutionQueryHandler(_gates);

    var result = await handler.Handle(new ListGatesByExecutionQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(2, result.Count);
  }

  [Fact]
  public async Task ListGatesByActivity_MapsToDtos()
  {
    IReadOnlyList<ExecutionGate> gates = new List<ExecutionGate> { NewGate(Guid.NewGuid()) };
    _gates.ListByActivityAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gates);
    var handler = new ListGatesByActivityQueryHandler(_gates);

    var result = await handler.Handle(new ListGatesByActivityQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Single(result);
  }

  [Fact]
  public async Task GetGateById_WhenFound_ReturnsDto()
  {
    var gate = NewGate(Guid.NewGuid());
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(gate);
    var handler = new GetGateByIdQueryHandler(_gates);

    var dto = await handler.Handle(new GetGateByIdQuery(gate.Id), CancellationToken.None);

    Assert.NotNull(dto);
    Assert.Equal(gate.Id.ToString(), dto!.Id);
  }

  [Fact]
  public async Task GetGateById_WhenMissing_ReturnsNull()
  {
    _gates.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ExecutionGate?)null);
    var handler = new GetGateByIdQueryHandler(_gates);

    var dto = await handler.Handle(new GetGateByIdQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Null(dto);
  }
}
