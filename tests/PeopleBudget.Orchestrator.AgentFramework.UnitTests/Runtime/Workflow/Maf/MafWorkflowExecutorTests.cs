using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

// SUITE DE PARIDADE do executor unico MAF: exatamente os mesmos cenarios da
// suite do GraphWorkflowExecutor legado (roteamento sucesso/falha, retries,
// gate de aprovacao, resume com bypass, guarda de iteracoes, cancelamento).
// Enquanto os dois executores coexistirem, as duas suites DEVEM passar — a
// remocao do legado so acontece com esta suite verde.
public class MafWorkflowExecutorTests
{
  private readonly IWorkflowRepository _workflowRepository = Substitute.For<IWorkflowRepository>();
  private readonly IExecutionGateRepository _gateRepository = Substitute.For<IExecutionGateRepository>();
  private readonly IAgentRepository _agentRepository = Substitute.For<IAgentRepository>();
  private readonly IWorkflowExecutionRepository _executionRepository = Substitute.For<IWorkflowExecutionRepository>();
  private readonly ILlmKeyResolver _llmKeyResolver = Substitute.For<ILlmKeyResolver>();
  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IActivityContextResolver _activityContextResolver = Substitute.For<IActivityContextResolver>();
  private readonly IWorkflowExecutionLifecycleService _lifecycle = Substitute.For<IWorkflowExecutionLifecycleService>();
  private readonly IWorkflowStepRuntimeService _stepRuntime = Substitute.For<IWorkflowStepRuntimeService>();
  private readonly ILogger<MafWorkflowExecutor> _logger = Substitute.For<ILogger<MafWorkflowExecutor>>();

  public MafWorkflowExecutorTests()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentAggregate.Create("Dev", "d", Guid.NewGuid()));
    _llmKeyResolver.ResolveAsync(Arg.Any<AgentAggregate>(), Arg.Any<PeopleBudget.Orchestrator.Domain.Aggregates.User.User?>(), Arg.Any<AiProviderId?>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedLlmConfig("key", "gpt-4o", null, "tier"));
    _activityContextResolver.ResolveAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns("ctx");
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("ok", 1, 0m));
  }

  private readonly ICliConcurrencyLimiter _cliLimiter =
    new CliConcurrencyLimiter(Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()));

  private readonly PeopleBudget.Orchestrator.Application.Interfaces.Activities.IActivityImpactSync _activityImpact =
    Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Activities.IActivityImpactSync>();

  private MafWorkflowExecutor CreateSut(IExecutionProgressStore? progressStore = null)
    => new(_workflowRepository, _agentRepository, _executionRepository, _llmKeyResolver,
           _userRepository, _activityContextResolver, _lifecycle, _stepRuntime,
           _cliLimiter, _gateRepository, Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()), _logger,
           _activityImpact, progressStore: progressStore);

  [Fact]
  public async Task ExecuteAsync_ProgressReachesRuntimeAndRecordsEachStepWithoutLeakingScope()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var saved = new System.Collections.Concurrent.ConcurrentQueue<ExecutionProgressSnapshot>();
    var store = Substitute.For<IExecutionProgressStore>();
    store.SaveAsync(Arg.Any<ExecutionProgressSnapshot>(), Arg.Any<CancellationToken>()).Returns(ci => {
      saved.Enqueue(ci.Arg<ExecutionProgressSnapshot>());
      return Task.CompletedTask;
    });
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>()).Returns(ci => {
      var progress = Application.Services.ExecutionProgressScope.Current;
      Assert.NotNull(progress);
      Assert.Equal(ci.Arg<WorkflowStepExecutionContext>().Step.Order, progress.Snapshot.StepOrder);
      Assert.Equal("PreparingWorkspace", progress.Snapshot.Phase);
      progress.SetPhase("RetrievingKnowledge");
      return new WorkflowStepExecutionResult("ok", 1, 0m);
    });

    var execution = await CreateSut(store).ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", []);

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    var finished = saved.Where(s => s.EndedAt is not null).ToArray();
    Assert.Equal(2, finished.Length);
    Assert.All(finished, snapshot => {
      Assert.Equal("Finished", snapshot.Status);
      Assert.Equal(execution.Id.ToString("D"), snapshot.ExecutionId);
      Assert.Contains(snapshot.Phases, phase => phase.Name == "WaitingForSlot" && phase.EndedAt is not null);
      Assert.Contains(snapshot.Phases, phase => phase.Name == "RetrievingKnowledge");
    });
    Assert.Null(Application.Services.ExecutionProgressScope.Current);
  }

  /// <summary>Faz o step 1 emitir os campos indicados; os demais respondem sem campo.</summary>
  private void ArrangeFirstStepEmitsFields(params (string Name, string[] Values)[] fields)
  {
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        if (order != 1)
          return new WorkflowStepExecutionResult("ok", 1, 0m);

        var emitted = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields)
          emitted[field.Name] = field.Values;

        return new WorkflowStepExecutionResult("ok", 1, 0m,
          new PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing.StepFieldsParseResult(
            emitted, Array.Empty<string>()));
      });
  }

  private static AgentId Aid() => AgentId.CreateNew();

  [Fact]
  public async Task HumanHandoff_ApprovalRunsNextAgentAndFinalApprovalEndsFlow()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), requiresApproval: true),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    workflow.RequireHumanHandoffs();
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var execution = await CreateSut().ExecuteAsync(workflow.Id, "s", "a", "c", []);
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal(1, Assert.Single(execution.StepRuns).StepOrder);
    _executionRepository.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);

    execution.Approve("Continuar", Guid.NewGuid());
    await CreateSut().ResumeAsync(execution.Id);
    Assert.Equal(new[] { 1, 2 }, execution.StepRuns.Select(r => r.StepOrder));
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal(2, execution.PendingHumanHandoff!.StepOrder);

    execution.Approve("Encerrar", Guid.NewGuid());
    await CreateSut().ResumeAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(2, execution.StepRuns.Count);
    Assert.Equal(2, execution.HumanHandoffApprovals.Count);
  }

  [Fact]
  public async Task LegacyBlockedDeveloperApprovalResumesAtReviewerInSameExecution()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(4, Aid()),
      WorkflowStepReflectionFactory.CreateStep(5, Aid()));
    workflow.RequireHumanHandoffs();
    var execution = WorkflowExecutionAggregate.Start(workflow.Id, "s", "DRH-1", []);
    var developer = execution.StartStepRun(null, "ExpertDeveloper", 4);
    execution.AddStepResult(Aid(), "ExpertDeveloper", 4, 400, 0m, "Parecer MongoDB pendente", EStepVerdict.Blocked);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    execution.AwaitApproval("Parecer pendente", 4);
    _workflowRepository.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    _executionRepository.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    Assert.True(execution.RestoreLegacyHumanHandoff(workflow, 4));
    execution.Approve("Prosseguir", Guid.NewGuid());
    var resumed = await CreateSut().ResumeAsync(execution.Id);
    Assert.Equal(execution.Id, resumed.Id);
    Assert.Equal(new[] { 4, 5 }, execution.StepRuns.Select(r => r.StepOrder));
    Assert.Equal(developer.Id, execution.StepRuns.First().Id);
    Assert.Equal(5, execution.PendingHumanHandoff!.StepOrder);
    await _stepRuntime.Received(1).ExecuteAsync(Arg.Is<WorkflowStepExecutionContext>(c => c.Step.Order == 5), Arg.Any<CancellationToken>());
    await _stepRuntime.DidNotReceive().ExecuteAsync(Arg.Is<WorkflowStepExecutionContext>(c => c.Step.Order == 4), Arg.Any<CancellationToken>());
    execution.Approve("Finalizar", Guid.NewGuid());
    await CreateSut().ResumeAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal("BLOQUEADO", execution.FinalVerdict);
    Assert.Equal(2, execution.StepRuns.Count);
  }

  [Fact]
  public async Task HumanHandoff_ContractFailureRetainsOutputAndAwaitsHumanInsteadOfFailing()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    workflow.RequireHumanHandoffs();
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("saida incompleta", 15, 0m,
        Fields: new PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing.StepFieldsParseResult(
          new Dictionary<string, IReadOnlyList<string>>(), new[] { "Campo ausente" })));
    var execution = await CreateSut().ExecuteAsync(workflow.Id, "s", "a", "c", []);
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal(15, execution.TotalTokens);
    Assert.True(Assert.Single(execution.StepRuns).Failed);
    Assert.Equal("saida incompleta", execution.PendingHumanHandoff!.Output);
    Assert.Equal(EStepVerdict.Blocked, execution.PendingHumanHandoff.TechnicalVerdict);
    await _stepRuntime.Received(1).ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_NoSteps_Completes()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    await _stepRuntime.DidNotReceive().ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_LinearDefaultRouting_RunsAllStepsInOrder()
  {
    // Cadeia linear = grafo degenerado sem arestas explicitas (tipo Simple).
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(new[] { 1, 2 }, execution.Steps.Select(s => s.StepOrder).OrderBy(x => x).ToArray());
  }

  [Fact]
  public async Task ExecuteAsync_MultipleSteps_RunsInOrderChainingPreviousOutput()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var captured = new List<WorkflowStepExecutionContext>();
    _stepRuntime.ExecuteAsync(Arg.Do<WorkflowStepExecutionContext>(c => captured.Add(c)), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("stepout", 5, 0.01m));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(2, execution.Steps.Count);
    Assert.Equal(10, execution.TotalTokens);
    Assert.Equal(2, captured.Count);
    Assert.Null(captured[0].PreviousOutput);
    Assert.Equal("stepout", captured[1].PreviousOutput);
    await _lifecycle.Received(2).ApplyImplementationAsync(
      Arg.Any<WorkflowExecutionAggregate>(), "stepout", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_SuccessRoutingWithExplicitNext_SkipsIntermediateStep()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), nextStepOnSuccess: 3),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(new[] { 1, 3 }, execution.Steps.Select(s => s.StepOrder).OrderBy(x => x).ToArray());
  }

  [Fact]
  public async Task ExecuteAsync_StepFailsWithoutFailureBranch_FailsExecution()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("step-fail"));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Equal("step-fail", execution.FailureReason);
    Assert.Contains(execution.Actions, a => a.ActionType == "graph.step.failure");
    Assert.Empty(execution.Steps);
  }

  /// <summary>
  /// Timeout NAO repete (RIC-227, Frente 7). Um passo que estourou o relogio repetido com o
  /// mesmo prompt e o mesmo ambiente chega ao mesmo lugar — so que uma hora depois. Em
  /// 03/08 foram tres tentativas de 60 minutos para uma falha ja conhecida na primeira.
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_StepTimesOut_ShouldNotRetry()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), maxRetries: 2));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var attempts = 0;
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns<WorkflowStepExecutionResult>(_ =>
      {
        attempts++;
        throw new StepTimeoutException("Execution backend 'x' exceeded timeout of 60 minute(s).");
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(1, attempts);
    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Contains("exceeded timeout", execution.FailureReason);
  }

  /// <summary>RIC-271: estouro do teto de voltas tambem nao repete — a nova tentativa pagaria as
  /// mesmas voltas.</summary>
  [Fact]
  public async Task ExecuteAsync_StepHitsTurnLimit_ShouldNotRetry()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), maxRetries: 2));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var attempts = 0;
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns<WorkflowStepExecutionResult>(_ =>
      {
        attempts++;
        throw new StepTurnLimitException("CLI 'claude' passou do teto de 60 voltas numa unica invocacao.");
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(1, attempts);
    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Contains("teto de 60 voltas", execution.FailureReason);
  }

  /// <summary>Falha comum continua repetindo — o corte e do timeout, nao do retry.</summary>
  [Fact]
  public async Task ExecuteAsync_StepFailsWithCommonError_ShouldStillRetry()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), maxRetries: 2));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var attempts = 0;
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns<WorkflowStepExecutionResult>(_ =>
      {
        attempts++;
        throw new InvalidOperationException("boom");
      });
    var sut = CreateSut();

    await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(3, attempts);
  }

  [Fact]
  public async Task ExecuteAsync_StepFailsWithFailureBranch_RoutesToFailureStep()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), nextStepOnFailure: 2),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        if (order == 1) throw new InvalidOperationException("boom-1");
        return new WorkflowStepExecutionResult("ok-2", 1, 0m);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Contains(execution.Actions, a => a.ActionType == "graph.step.failure");
    Assert.Equal(new[] { 2 }, execution.Steps.Select(s => s.StepOrder).ToArray());
  }

  [Fact]
  public async Task ExecuteAsync_TransientFailureWithinRetryBudget_Recovers()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), maxRetries: 1));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var calls = 0;
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(_ =>
      {
        calls++;
        if (calls == 1) throw new InvalidOperationException("transient");
        return new WorkflowStepExecutionResult("recovered", 1, 0m);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Single(execution.Steps);
    Assert.Equal(2, calls);
    Assert.Contains(execution.Actions, a => a.ActionType == "graph.step.failure");
  }

  [Fact]
  public async Task ExecuteAsync_ApprovalGate_AwaitsApproval()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), requiresApproval: true));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    await _stepRuntime.DidNotReceive().ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ResumeAsync_ApprovalBypassed_SkipsGateAndRuns()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.AwaitApproval("gate");
    execution.Approve("go");
    _executionRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.Simple,
        WorkflowStepReflectionFactory.CreateStep(1, Aid(), requiresApproval: true)));
    var sut = CreateSut();

    var result = await sut.ResumeAsync(execution.Id);

    Assert.Equal(EExecutionStatus.Completed, result.Status);
    Assert.False(result.ApprovalBypassed);
    Assert.Single(result.Steps);
  }

  [Fact]
  public async Task ExecuteAsync_SelfLoop_HitsMaxIterationsAndFails()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), nextStepOnSuccess: 1));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Contains("Max graph iterations", execution.FailureReason);
  }

  /// <summary>Antes do envelope, o ramo de failure recebia o output do step
  /// ANTERIOR e o erro era descartado. Agora o motivo da falha viaja como
  /// feedback e fica registrado no resultado do step que o recebeu.</summary>
  [Fact]
  public async Task ExecuteAsync_StepFailsWithFailureBranch_CarriesErrorAsFeedback()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), nextStepOnFailure: 2),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        if (order == 1) throw new InvalidOperationException("boom-1");
        return new WorkflowStepExecutionResult("ok-2", 1, 0m);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    var recoveryStep = Assert.Single(execution.Steps);
    Assert.Equal(2, recoveryStep.StepOrder);
    Assert.Equal("boom-1", recoveryStep.Feedback);
  }

  [Fact]
  public async Task ExecuteAsync_LinearChain_CountsEachEdgeOnce()
  {
    var first = WorkflowStepReflectionFactory.CreateStep(1, Aid());
    var second = WorkflowStepReflectionFactory.CreateStep(2, Aid());
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple, first, second);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(1, execution.EdgeTraversalCount(null, first.Id.Value));
    Assert.Equal(1, execution.EdgeTraversalCount(first.Id.Value, second.Id.Value));
  }

  /// <summary>Prova que a contagem e por ARESTA e nao global: no self-loop a
  /// aresta de entrada pela raiz fica em 1 enquanto a aresta de retorno acumula.</summary>
  [Fact]
  public async Task ExecuteAsync_SelfLoop_CountsReturnEdgeSeparatelyFromRootEdge()
  {
    var only = WorkflowStepReflectionFactory.CreateStep(1, Aid(), nextStepOnSuccess: 1);
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.FullGraph, only);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Equal(1, execution.EdgeTraversalCount(null, only.Id.Value));
    Assert.True(execution.EdgeTraversalCount(only.Id.Value, only.Id.Value) > 1);
  }

  private static AgentAggregate AgentWithScopeContract(bool required = true)
  {
    var agent = AgentAggregate.Create("Architect", "d", Guid.NewGuid());
    agent.ReplaceFields(
      new[]
      {
        new PeopleBudget.Orchestrator.Domain.Aggregates.Agent.AgentFieldSpec(
          "scope",
          PeopleBudget.Orchestrator.Domain.Enums.EAgentFieldType.List,
          required,
          new[] { "backend", "frontend" },
          "Areas afetadas.")
      },
      Guid.NewGuid());
    return agent;
  }

  private static string WithFieldsBlock(string json) => $"relatorio\n\n```step-fields\n{json}\n```";

  [Fact]
  public async Task ExecuteAsync_AgentEmitsFields_ReachesStepResultAndEnvelope()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentWithScopeContract());
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.Simple, WorkflowStepReflectionFactory.CreateStep(1, Aid())));
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci => new WorkflowStepExecutionResult(
        WithFieldsBlock("{ \"scope\": [\"backend\", \"frontend\"] }"), 1, 0m,
        PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing.StepFieldsParser.Parse(
          WithFieldsBlock("{ \"scope\": [\"backend\", \"frontend\"] }"),
          ci.Arg<WorkflowStepExecutionContext>().Agent.Fields)));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    var step = Assert.Single(execution.Steps);
    Assert.Equal(new[] { "backend", "frontend" }, step.Fields!["scope"]);
  }

  /// <summary>Violacao com tentativa restante repete o step, e a repeticao
  /// recebe o reforco dizendo o que falhou.</summary>
  [Fact]
  public async Task ExecuteAsync_ContractViolationWithRetryLeft_StopsWithoutRepeatingImplementation()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentWithScopeContract());
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.Simple, WorkflowStepReflectionFactory.CreateStep(1, Aid(), maxRetries: 1)));

    var reinforcements = new List<string?>();
    var calls = 0;
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var context = ci.Arg<WorkflowStepExecutionContext>();
        reinforcements.Add(context.ContractReinforcement);
        calls++;
        var output = calls == 1 ? "esqueci o bloco" : WithFieldsBlock("{ \"scope\": [\"backend\"] }");
        return new WorkflowStepExecutionResult(output, 1, 0m,
          PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing.StepFieldsParser.Parse(
            output, context.Agent.Fields));
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Equal(1, calls);
    Assert.Null(reinforcements[0]);
    Assert.Empty(execution.Steps);
    Assert.Equal(1, execution.TotalTokens);
    Assert.True(Assert.Single(execution.StepRuns).Failed);
  }

  /// <summary>Esgotadas as tentativas o step NAO falha: variacao de formato de
  /// LLM nao pode virar quebra de execucao. Fica o rastro na trilha.</summary>
  [Fact]
  public async Task ExecuteAsync_ContractViolationExhausted_FailsAndPreservesOutputAndUsage()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentWithScopeContract());
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.Simple, WorkflowStepReflectionFactory.CreateStep(1, Aid())));
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci => new WorkflowStepExecutionResult("sem bloco nenhum", 1, 0m,
        PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing.StepFieldsParser.Parse(
          "sem bloco nenhum", ci.Arg<WorkflowStepExecutionContext>().Agent.Fields)));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Equal("BLOQUEADO", execution.FinalVerdict);
    Assert.Contains(execution.Actions, a => a.ActionType == "graph.step.contract");
    Assert.Empty(execution.Steps);
    Assert.Equal(1, execution.TotalTokens);
    Assert.Equal("sem bloco nenhum", Assert.Single(execution.StepRuns).OutputSummary);
  }

  /// <summary>Agente sem contrato declarado nao paga nada: nenhuma violacao,
  /// nenhuma repeticao, nenhum rastro.</summary>
  [Fact]
  public async Task ExecuteAsync_AgentWithoutContract_BehavesExactlyAsBefore()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(WorkflowStepReflectionFactory.WorkflowWith(
        EWorkflowType.Simple, WorkflowStepReflectionFactory.CreateStep(1, Aid())));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.DoesNotContain(execution.Actions, a => a.ActionType == "graph.step.contract");
    Assert.Null(Assert.Single(execution.Steps).Fields);
  }

  private static WorkflowStepReflectionFactory.RouteSpec RouteTo(
    int targetOrder,
    string? value = "backend",
    PeopleBudget.Orchestrator.Domain.Enums.EWorkflowRouteOperator op
      = PeopleBudget.Orchestrator.Domain.Enums.EWorkflowRouteOperator.Contains,
    bool isDefault = false)
    => new(isDefault ? null : "scope", op, value, targetOrder, isDefault);

  /// <summary>Faz o step 1 emitir os campos indicados, e os demais steps
  /// responderem sem campo nenhum.</summary>
  private void ArrangeFirstStepEmits(params string[] scope)
  {
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        if (order != 1)
          return new WorkflowStepExecutionResult("ok", 1, 0m);

        var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
          ["scope"] = scope
        };
        return new WorkflowStepExecutionResult("ok", 1, 0m,
          new PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing.StepFieldsParseResult(
            fields, Array.Empty<string>()));
      });
  }

  [Fact]
  public async Task ExecuteAsync_RouteMatches_TakesTheMatchingBranch()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[]
      {
        RouteTo(2, "backend"),
        RouteTo(3, "frontend")
      }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(new[] { 1, 3 }, execution.Steps.Select(s => s.StepOrder).OrderBy(x => x).ToArray());
  }

  /// <summary>Caso canonico do epico: o arquiteto diz backend E frontend, os dois
  /// ramos disparam.</summary>
  [Fact]
  public async Task ExecuteAsync_TwoRoutesMatch_BothBranchesRun()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[]
      {
        RouteTo(2, "backend"),
        RouteTo(3, "frontend")
      }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend", "frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    var orders = execution.Steps.Select(s => s.StepOrder).ToList();
    Assert.Contains(2, orders);
    Assert.Contains(3, orders);
  }

  /// <summary>
  /// LIMITACAO CONHECIDA, some com o Join da RIC-126. Um step de ramo que nao
  /// declara rota propria cai no proximo por Order — entao, numa bifurcacao sem
  /// no de convergencia, o step seguinte executa uma vez por ramo. Fixado em
  /// teste para que a chegada do Join seja verificavel por diferenca.
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_FanOutWithoutJoin_RunsDownstreamStepOncePerBranch()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[]
      {
        RouteTo(2, "backend"),
        RouteTo(3, "frontend")
      }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend", "frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(2, execution.Steps.Count(s => s.StepOrder == 3));
  }

  /// <summary>
  /// Topologia real de bifurcacao->join: o step 1 (Normal, com rotas) emite scope
  /// e roteia backend->2 e frontend->3; os steps 2 e 3 sao os ramos, ambos
  /// seguindo para o Join (4); o step 5 vem depois. Prova a propagacao do
  /// ConvergenceCount pelos steps de ramo e a convergencia no Join.
  /// </summary>
  private PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow BifurcationToJoin(EJoinPolicy policy)
    => WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[] { RouteTo(2, "backend"), RouteTo(3, "frontend") }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid(), nextStepOnSuccess: 4),
      WorkflowStepReflectionFactory.CreateStep(3, Aid(), nextStepOnSuccess: 4),
      WorkflowStepReflectionFactory.CreateStep(4, Aid(), stepType: EStepType.Join, joinPolicy: policy, nextStepOnSuccess: 5),
      WorkflowStepReflectionFactory.CreateStep(5, Aid()));

  /// <summary>Inverte a limitacao da RIC-125: com os dois ramos percorridos, o
  /// step apos o Join roda UMA vez, nao uma por ramo.</summary>
  [Fact]
  public async Task ExecuteAsync_JoinAllOf_RunsDownstreamOnceAfterBothBranches()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(EJoinPolicy.AllOf));
    ArrangeFirstStepEmits("backend", "frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(new[] { 2, 3 }, execution.Steps.Where(s => s.StepOrder is 2 or 3).Select(s => s.StepOrder).OrderBy(x => x).ToArray());
    Assert.Single(execution.Steps.Where(s => s.StepOrder == 4));
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 5));
  }

  /// <summary>Skip: so frontend casa; o fork nao carimba fan-out; o Join segue na
  /// primeira chegada sem travar esperando o ramo backend que nunca vem.</summary>
  [Fact]
  public async Task ExecuteAsync_JoinAllOf_WithSkippedBranch_DoesNotDeadlock()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(EJoinPolicy.AllOf));
    ArrangeFirstStepEmits("frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.DoesNotContain(2, execution.Steps.Select(s => s.StepOrder));
    Assert.Contains(3, execution.Steps.Select(s => s.StepOrder));
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 5));
  }

  /// <summary>O Join nao carrega agente nem chama o runtime service.</summary>
  [Fact]
  public async Task ExecuteAsync_JoinStep_DoesNotInvokeRuntimeService()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(EJoinPolicy.AllOf));
    ArrangeFirstStepEmits("backend", "frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    var joinStep = execution.Steps.Single(s => s.StepOrder == 4);
    Assert.Equal(0, joinStep.TokensUsed);
    await _stepRuntime.DidNotReceive().ExecuteAsync(
      Arg.Is<WorkflowStepExecutionContext>(c => c.Step.Order == 4), Arg.Any<CancellationToken>());
  }

  /// <summary>AnyOf segue na primeira chegada; o downstream roda uma vez.</summary>
  [Fact]
  public async Task ExecuteAsync_JoinAnyOf_ProceedsOnFirstArrival()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(EJoinPolicy.AnyOf));
    ArrangeFirstStepEmits("backend", "frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 5));
  }

  /// <summary>Skip: nenhuma rota do ramo casa, a default pula direto.</summary>
  [Fact]
  public async Task ExecuteAsync_NoRouteMatches_TakesDefaultRoute()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[]
      {
        RouteTo(2, "backend"),
        RouteTo(3, isDefault: true)
      }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("mobile");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(new[] { 1, 3 }, execution.Steps.Select(s => s.StepOrder).OrderBy(x => x).ToArray());
  }

  /// <summary>A rota que casa manda para o step terminal (maior Order); a default
  /// mandaria para o step 2. Se a default disparasse junto, o step 2 apareceria.</summary>
  [Fact]
  public async Task ExecuteAsync_DefaultRoute_DoesNotFireWhenAnotherMatches()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[]
      {
        RouteTo(3, "backend"),
        RouteTo(2, isDefault: true)
      }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(new[] { 1, 3 }, execution.Steps.Select(s => s.StepOrder).OrderBy(x => x).ToArray());
    Assert.DoesNotContain(2, execution.Steps.Select(s => s.StepOrder));
  }

  /// <summary>Sem rota casada e sem default, o fluxo cai no proximo por Order —
  /// o mesmo que ja acontece quando nao ha aresta de sucesso explicita.</summary>
  [Fact]
  public async Task ExecuteAsync_NoMatchAndNoDefault_FallsThroughByOrder()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("mobile");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Contains(2, execution.Steps.Select(s => s.StepOrder));
  }

  /// <summary>No de decisao nao gasta CLI: roteia sobre o envelope que chegou,
  /// sem carregar agente nem chamar o runtime service.</summary>
  [Fact]
  public async Task ExecuteAsync_ConditionalRouteStep_DoesNotInvokeRuntimeService()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(
        2, Aid(), stepType: EStepType.ConditionalRoute, routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(new[] { 1, 2, 3 }, execution.Steps.Select(s => s.StepOrder).OrderBy(x => x).ToArray());

    var decision = execution.Steps.Single(s => s.StepOrder == 2);
    Assert.Equal(0, decision.TokensUsed);
    Assert.Equal(0m, decision.CostUsd);

    await _stepRuntime.DidNotReceive().ExecuteAsync(
      Arg.Is<WorkflowStepExecutionContext>(c => c.Step.Order == 2), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-227: o no de decisao nao pode herdar a saida do step anterior.
  /// Herdando, um step que nao executou nada aparecia na timeline com o trabalho
  /// alheio — foi assim que uma execucao inteira chegou ao gate final sem
  /// implementacao.</summary>
  [Fact]
  public async Task ExecuteAsync_ConditionalRouteStep_RegistersDecisionWithoutInheritingPreviousOutput()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(
        2, Aid(), stepType: EStepType.ConditionalRoute, routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    var previous = execution.Steps.Single(s => s.StepOrder == 1);
    var decision = execution.Steps.Single(s => s.StepOrder == 2);

    Assert.Equal(EStepExecutionKind.RoutingDecision, decision.Kind);
    Assert.False(decision.RanAgent);
    Assert.NotEqual(previous.Output, decision.Output);
    Assert.Contains("Decisao do step 2", decision.Output);
    Assert.True(previous.RanAgent);
  }

  /// <summary>RIC-227: nenhuma rota condicional casando NAO derruba o fluxo — existe
  /// uma aresta padrao implicita para o proximo step. O que nao pode e isso acontecer
  /// em silencio: a decisao registra explicitamente que caiu no caminho padrao.</summary>
  [Fact]
  public async Task ExecuteAsync_ConditionalRouteWithNoMatchingRoute_RecordsFallbackExplicitly()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(
        2, Aid(), stepType: EStepType.ConditionalRoute, routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("frontend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    var decision = execution.Steps.Single(s => s.StepOrder == 2);

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Contains("NENHUMA rota condicional casou", decision.Output);
    Assert.Contains("caminho padrao", decision.Output);
    Assert.Contains("scope=[frontend]", decision.Output);
    Assert.Equal(EStepExecutionKind.RoutingDecision, decision.Kind);
  }

  /// <summary>RIC-227: quem decide em quais repositorios a atividade mexe e o AGENTE
  /// ARQUITETO, durante o fluxo — a atividade normalmente nasce sem essa informacao. A
  /// declaracao dele passa a valer para a execucao e o workspace e resolvido de novo, para o
  /// Desenvolvedor cair no repositorio certo em vez de rodar fora do destino.</summary>
  [Fact]
  public async Task ExecuteAsync_WhenAgentDeclaresImpact_ExecutionLearnsTheRepositories()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmitsFields(("subprojetos", new[] { "Library", "Management" }));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(new[] { "Library", "Management" }, execution.Projects.ToArray());

    await _lifecycle.Received().ResolveWorkspaceAsync(
      execution,
      Arg.Is<IReadOnlyCollection<string>>(p => p.Contains("Library") && p.Contains("Management")),
      Arg.Any<string>(),
      Arg.Any<UserId?>(),
      Arg.Any<CancellationToken>());
  }

  /// <summary>Etapa que nao se pronuncia sobre impacto nao pode ZERAR a decisao ja tomada
  /// pelo Arquiteto: o Desenvolvedor perderia o repositorio no meio do fluxo.</summary>
  [Fact]
  public async Task ExecuteAsync_WhenLaterStepDeclaresNothing_KeepsThePreviousImpact()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmitsFields(("subprojetos", new[] { "Library" }));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(new[] { "Library" }, execution.Projects.ToArray());
  }

  /// <summary>A decisao tem de voltar para o cadastro da atividade, senao ela se perde
  /// quando a execucao termina.</summary>
  [Fact]
  public async Task ExecuteAsync_WhenAgentDeclaresImpact_WritesItBackToTheActivity()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmitsFields(("subprojetos", new[] { "UI" }));
    var activityId = Guid.NewGuid();
    var sut = CreateSut();

    await sut.ExecuteAsync(
      WorkflowId.CreateNew(), "s", "a", "c", new List<string>(), activityId: activityId);

    await _activityImpact.Received().ApplyAsync(
      activityId,
      Arg.Is<IReadOnlyCollection<string>>(p => p.Contains("UI")),
      Arg.Any<Guid>(),
      Arg.Any<CancellationToken>());
  }

  /// <summary>Falha ao gravar na atividade nao pode derrubar a execucao: o fluxo ja aprendeu
  /// os repositorios, e perder o registro no cadastro e ruido, nao perda de trabalho.</summary>
  [Fact]
  public async Task ExecuteAsync_WhenWritingImpactToActivityFails_ExecutionStillCompletes()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmitsFields(("subprojetos", new[] { "Library" }));
    _activityImpact
      .ApplyAsync(Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
      .Returns<IReadOnlyCollection<string>>(_ => throw new InvalidOperationException("cadastro fora"));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(new[] { "Library" }, execution.Projects.ToArray());
  }

  /// <summary>RIC-227 (Frente 2): o Modelo A gravava so o RESULTADO (`Steps`), enquanto a
  /// tela le o ANDAMENTO (`StepRuns`) — etapa concluida no banco e invisivel na tela, com
  /// progresso parado em 0/0.</summary>
  [Fact]
  public async Task ExecuteAsync_RegistersStepRunsSoTheTimelineHasSomethingToShow()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(2, execution.StepRuns.Count);
    Assert.All(execution.StepRuns, run => Assert.Equal("Maf", run.ExecutionMode));
    Assert.All(execution.StepRuns, run => Assert.NotNull(run.EndedAt));
    Assert.Equal(new[] { 1, 2 }, execution.StepRuns.Select(r => r.StepOrder).OrderBy(o => o).ToArray());
  }

  /// <summary>RIC-227: o total de tokens e do RESULTADO do step. Registrar o andamento nao
  /// pode somar de novo — a execucao apareceria com o dobro do custo real.</summary>
  [Fact]
  public async Task ExecuteAsync_StepRunRegistration_DoesNotDoubleCountTokens()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("ok", 7, 0.5m));
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(7, execution.TotalTokens);
    Assert.Equal(0.5m, execution.TotalCostUsd);
  }

  /// <summary>RIC-227 (Frente 3): quando uma rota leva o fluxo por um atalho, as etapas
  /// contornadas sumiam da timeline — olhando depois, ninguem distinguia "foi pulada" de
  /// "nao existe neste workflow".</summary>
  [Fact]
  public async Task ExecuteAsync_WhenARouteSkipsSteps_TheSkippedOnesAreRegisteredWithReason()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    var pulada = Assert.Single(execution.StepRuns.Where(run => run.IsSkipped));
    Assert.Equal(2, pulada.StepOrder);
    Assert.Contains("nao percorrida", pulada.OutputSummary);
    Assert.DoesNotContain(execution.StepRuns.Where(run => !run.IsSkipped), run => run.StepOrder == 2m);
  }

  /// <summary>Sem atalho, nada e marcado como pulado: o caminho completo nao pode gerar
  /// ruido de etapa fantasma na timeline.</summary>
  [Fact]
  public async Task ExecuteAsync_WhenAllStepsRun_NothingIsMarkedAsSkipped()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.DoesNotContain(execution.StepRuns, run => run.IsSkipped);
  }

  /// <summary>RIC-227 (criterio de saude): passo com agente cadastrado que termina sem
  /// executar agente nenhum vira aviso na execucao, emitido no fim do proprio passo —
  /// para o operador ver antes de aprovar os gates seguintes, e nao so no parecer final.</summary>
  [Fact]
  public async Task ExecuteAsync_StepWithAgentThatNeverRan_RaisesHealthWarning()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(
        2, Aid(), stepType: EStepType.ConditionalRoute, routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    var warning = Assert.Single(execution.HealthWarnings);
    Assert.Equal("step.agent.not.executed", warning.Code);
    Assert.Contains("step 2", warning.Target);
    Assert.Contains("NAO foi executado", warning.Message);
  }

  /// <summary>O aviso de saude nao pode duplicar quando o mesmo passo e reexecutado
  /// (retomada de gate refaz o trecho do grafo).</summary>
  [Fact]
  public async Task ExecuteAsync_SameStepReached_DoesNotDuplicateHealthWarning()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(
        2, Aid(), stepType: EStepType.ConditionalRoute, routes: new[] { RouteTo(3, "backend") }),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeFirstStepEmits("backend");
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    var existing = Assert.Single(execution.HealthWarnings);
    execution.AddHealthWarning(existing.Code, existing.Target, "mensagem repetida de outra passagem");

    Assert.Single(execution.HealthWarnings);
  }

  /// <summary>RIC-227: no de decisao sem nenhuma aresta de saida nao pode encerrar o
  /// fluxo em silencio com cara de sucesso.</summary>
  [Fact]
  public async Task ExecuteAsync_ConditionalRouteWithoutAnyOutgoingEdge_FailsLoudly()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()),
      WorkflowStepReflectionFactory.CreateStep(2, Aid(), stepType: EStepType.ConditionalRoute));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Contains("nao tem nenhuma aresta de saida", execution.FailureReason);
  }

  [Fact]
  public async Task ExecuteAsync_CancelledToken_CancelsExecution()
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, Aid()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var sut = CreateSut();
    using var cts = new CancellationTokenSource();
    cts.Cancel();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>(), ct: cts.Token);

    Assert.Equal(EExecutionStatus.Cancelled, execution.Status);
  }
}
