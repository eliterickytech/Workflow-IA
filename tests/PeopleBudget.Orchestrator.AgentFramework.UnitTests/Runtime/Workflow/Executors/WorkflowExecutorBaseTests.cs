using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;

// Exercita a orquestracao da classe base (ExecuteAsync/ResumeAsync) atraves de
// uma subclasse controlavel cujo ExecuteWorkflowCoreAsync e um delegate. Isola a
// logica de ciclo de vida (start, complete/cancel/fail, finalize) das
// implementacoes concretas sequencial/grafo.
public class WorkflowExecutorBaseTests
{
  private sealed class TestableWorkflowExecutor : WorkflowExecutorBase
  {
    private readonly Func<WorkflowExecutionAggregate, int, Task> _core;

    public TestableWorkflowExecutor(
      IWorkflowRepository workflowRepository,
      IAgentRepository agentRepository,
      IWorkflowExecutionRepository executionRepository,
      ILlmKeyResolver llmKeyResolver,
      IUserRepository userRepository,
      IActivityContextResolver activityContextResolver,
      IWorkflowExecutionLifecycleService lifecycleService,
      IWorkflowStepRuntimeService stepRuntimeService,
      Func<WorkflowExecutionAggregate, int, Task> core)
      : base(workflowRepository, agentRepository, executionRepository, llmKeyResolver,
             userRepository, activityContextResolver, lifecycleService, stepRuntimeService)
    {
      _core = core;
    }

    public bool CoreInvoked { get; private set; }
    public int CapturedStartAfterStep { get; private set; }
    public string? CapturedActivityContext { get; private set; }
    public UserAggregate? CapturedUser { get; private set; }

    protected override async Task ExecuteWorkflowCoreAsync(
      WorkflowAggregate workflow,
      WorkflowExecutionAggregate execution,
      UserAggregate? user,
      string activity,
      string activityContext,
      List<string> projects,
      int startAfterStep,
      CancellationToken ct)
    {
      CoreInvoked = true;
      CapturedStartAfterStep = startAfterStep;
      CapturedActivityContext = activityContext;
      CapturedUser = user;
      await _core(execution, startAfterStep);
    }
  }

  private readonly IWorkflowRepository _workflowRepository = Substitute.For<IWorkflowRepository>();
  private readonly IAgentRepository _agentRepository = Substitute.For<IAgentRepository>();
  private readonly IWorkflowExecutionRepository _executionRepository = Substitute.For<IWorkflowExecutionRepository>();
  private readonly ILlmKeyResolver _llmKeyResolver = Substitute.For<ILlmKeyResolver>();
  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IActivityContextResolver _activityContextResolver = Substitute.For<IActivityContextResolver>();
  private readonly IWorkflowExecutionLifecycleService _lifecycle = Substitute.For<IWorkflowExecutionLifecycleService>();
  private readonly IWorkflowStepRuntimeService _stepRuntime = Substitute.For<IWorkflowStepRuntimeService>();

  private TestableWorkflowExecutor CreateSut(Func<WorkflowExecutionAggregate, int, Task> core)
    => new(_workflowRepository, _agentRepository, _executionRepository, _llmKeyResolver,
           _userRepository, _activityContextResolver, _lifecycle, _stepRuntime, core);

  private static WorkflowAggregate SampleWorkflow()
    => WorkflowAggregate.Create("n", "d", EWorkflowType.Middle, EWorkflowContext.Backend, Guid.NewGuid());

  // ── ExecuteAsync ───────────────────────────────────────────────────────────

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task ChecklistPendente_ImpedeConclusaoTantoNaExecucaoQuantoNaRetomada(bool resume)
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(SampleWorkflow());
    _lifecycle.PublishDeliveryToTrackerAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>())
      .Returns(_ => Task.FromException(new ExecutionChecklistPendingException("8 itens pendentes", ["branch"])));
    var sut = CreateSut((_, _) => Task.CompletedTask);
    WorkflowExecutionAggregate result;
    if (resume)
    {
      var previous = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "S", "DRHOPERACAO-919", "", []);
      previous.Fail("anterior");
      previous.ClearDomainEvents();
      _executionRepository.GetByIdAsync(previous.Id, Arg.Any<CancellationToken>()).Returns(previous);
      result = await sut.ResumeAsync(previous.Id);
    }
    else
      result = await sut.ExecuteAsync(WorkflowId.CreateNew(), "S", "DRHOPERACAO-919", "", []);

    Assert.Equal(EExecutionStatus.Failed, result.Status);
    Assert.Contains("8 itens pendentes", result.FailureReason);
    Assert.Single(result.DomainEvents.OfType<PeopleBudget.Orchestrator.Domain.Events.WorkflowCompletedEvent>());
  }

  [Fact]
  public async Task ExecuteAsync_WorkflowNotFound_Throws()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns((WorkflowAggregate?)null);
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await Assert.ThrowsAsync<WorkflowNotFoundException>(() =>
      sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>()));
  }

  [Fact]
  public async Task ExecuteAsync_HappyPath_StartsRunsAndCompletes()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(SampleWorkflow());
    _activityContextResolver.ResolveAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns("RESOLVED");
    var sut = CreateSut((_, _) => Task.CompletedTask);

    var execution = await sut.ExecuteAsync(
      WorkflowId.CreateNew(), "sprint1", "ACT-1", "rawctx", new List<string> { "P1" });

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.True(sut.CoreInvoked);
    Assert.Equal(0, sut.CapturedStartAfterStep);
    Assert.Equal("RESOLVED", sut.CapturedActivityContext);
    Assert.Equal("RESOLVED", execution.Context);
    await _executionRepository.Received(1).AddAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
    await _lifecycle.Received(1).ResolveWorkspaceAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<IReadOnlyCollection<string>>(), "ACT-1", Arg.Any<UserId?>(), Arg.Any<CancellationToken>());
    await _lifecycle.Received(1).MaterializeBranchAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
    await _lifecycle.Received(1).RunRepositoryPostExecutionGatesAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
    await _lifecycle.Received(1).DistillMemoryAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
    await _lifecycle.Received(1).PublishDeliveryToTrackerAsync(
      Arg.Is<WorkflowExecutionAggregate>(e => e.Status == EExecutionStatus.Completed), Arg.Any<CancellationToken>());
    await _executionRepository.Received().UpdateAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_UserIdNull_DoesNotQueryUserRepository()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    await _userRepository.DidNotReceive().GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
    Assert.Null(sut.CapturedUser);
  }

  [Fact]
  public async Task ExecuteAsync_UserIdProvided_ResolvesUser()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(SampleWorkflow());
    var user = UserAggregate.Create();
    _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await sut.ExecuteAsync(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>(), userId: UserId.CreateNew());

    await _userRepository.Received(1).GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
    Assert.Same(user, sut.CapturedUser);
  }

  [Fact]
  public async Task ExecuteAsync_CoreLeavesNonRunningStatus_DoesNotComplete()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(SampleWorkflow());
    var sut = CreateSut((execution, _) =>
    {
      execution.AwaitApproval("needs approval");
      return Task.CompletedTask;
    });

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    await _lifecycle.DidNotReceive().PublishDeliveryToTrackerAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_CoreThrowsOperationCanceled_CancelsExecution()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => throw new OperationCanceledException());

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Cancelled, execution.Status);
    await _lifecycle.Received(1).DistillMemoryAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_CoreThrowsGeneric_FailsExecutionWithMessage()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => throw new InvalidOperationException("boom"));

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Equal("boom", execution.FailureReason);
  }

  // ── ResumeAsync ────────────────────────────────────────────────────────────

  [Fact]
  public async Task ResumeAsync_ExecutionNotFound_Throws()
  {
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
      .Returns((WorkflowExecutionAggregate?)null);
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await Assert.ThrowsAsync<DomainException>(() => sut.ResumeAsync(Guid.NewGuid()));
  }

  [Theory]
  [InlineData(EExecutionStatus.Running)]
  [InlineData(EExecutionStatus.Completed)]
  [InlineData(EExecutionStatus.Cancelled)]
  public async Task ResumeAsync_StatusNotResumable_Throws(EExecutionStatus status)
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    if (status == EExecutionStatus.Completed) execution.Complete();
    else if (status == EExecutionStatus.Cancelled) execution.Cancel();
    // Running: fica no estado inicial.

    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await Assert.ThrowsAsync<DomainException>(() => sut.ResumeAsync(execution.Id));
  }

  [Fact]
  public async Task ResumeAsync_WorkflowNotFound_Throws()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.Fail("prev failure");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns((WorkflowAggregate?)null);
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await Assert.ThrowsAsync<WorkflowNotFoundException>(() => sut.ResumeAsync(execution.Id));
  }

  [Fact]
  public async Task ResumeAsync_FromFailed_ResumesAndCompletes_NoStepsStartAfterZero()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.Fail("prev failure");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => Task.CompletedTask);

    var result = await sut.ResumeAsync(execution.Id);

    Assert.Equal(EExecutionStatus.Completed, result.Status);
    Assert.Equal(0, sut.CapturedStartAfterStep);
    Assert.Null(result.FailureReason);
  }

  [Fact]
  public async Task ResumeAsync_WithPriorSteps_StartsAfterMaxStepOrder()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.AddStepResult(AgentId.CreateNew(), "AgentA", 1, 10, 0.1m, "out1");
    execution.AddStepResult(AgentId.CreateNew(), "AgentB", 3, 10, 0.1m, "out3");
    execution.Fail("prev failure");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => Task.CompletedTask);

    await sut.ResumeAsync(execution.Id);

    Assert.Equal(3, sut.CapturedStartAfterStep);
  }

  [Fact]
  public async Task ResumeAsync_CoreThrowsGeneric_FailsExecution()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.Fail("prev failure");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => throw new InvalidOperationException("resume-boom"));

    var result = await sut.ResumeAsync(execution.Id);

    Assert.Equal(EExecutionStatus.Failed, result.Status);
    Assert.Equal("resume-boom", result.FailureReason);
  }

  [Fact]
  public async Task ResumeAsync_CoreThrowsOperationCanceled_CancelsExecution()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.Fail("prev failure");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(SampleWorkflow());
    var sut = CreateSut((_, _) => throw new OperationCanceledException());

    var result = await sut.ResumeAsync(execution.Id);

    Assert.Equal(EExecutionStatus.Cancelled, result.Status);
  }
}
