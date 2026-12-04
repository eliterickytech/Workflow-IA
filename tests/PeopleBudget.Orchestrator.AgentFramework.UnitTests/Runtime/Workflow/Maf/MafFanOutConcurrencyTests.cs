using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

/// <summary>
/// RIC-129: o runner MAF ja executa os ramos de um fan-out em paralelo
/// (Task.WhenAll no superstep). Estes testes provam que o caminho concorrente e
/// SEGURO (estado integro no Join, nenhum ramo orfao) e que a flag ParallelFanOut
/// controla o teto de CLIs simultaneas por execucao (1 quando desligada, N quando
/// ligada).
/// </summary>
public class MafFanOutConcurrencyTests
{
  private readonly IWorkflowRepository _workflowRepository = Substitute.For<IWorkflowRepository>();
  private readonly IAgentRepository _agentRepository = Substitute.For<IAgentRepository>();
  private readonly IWorkflowExecutionRepository _executionRepository = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IExecutionGateRepository _gateRepository = Substitute.For<IExecutionGateRepository>();
  private readonly ILlmKeyResolver _llmKeyResolver = Substitute.For<ILlmKeyResolver>();
  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IActivityContextResolver _activityContextResolver = Substitute.For<IActivityContextResolver>();
  private readonly IWorkflowExecutionLifecycleService _lifecycle = Substitute.For<IWorkflowExecutionLifecycleService>();
  private readonly IWorkflowStepRuntimeService _stepRuntime = Substitute.For<IWorkflowStepRuntimeService>();
  private readonly ILogger<MafWorkflowExecutor> _logger = Substitute.For<ILogger<MafWorkflowExecutor>>();

  private int _branchConcurrent;
  private int _branchMaxConcurrent;

  public MafFanOutConcurrencyTests()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentAggregate.Create("Dev", "d", Guid.NewGuid()));
    _llmKeyResolver.ResolveAsync(Arg.Any<AgentAggregate>(), Arg.Any<PeopleBudget.Orchestrator.Domain.Aggregates.User.User?>(), Arg.Any<AiProviderId?>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedLlmConfig("key", "gpt-4o", null, "tier"));
    _activityContextResolver.ResolveAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns("ctx");
  }

  private MafWorkflowExecutor CreateSut(int maxBranchesPerExecution)
  {
    var options = Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions
    {
      MaxConcurrentClisPerHost = 8,
      MaxConcurrentBranchesPerExecution = maxBranchesPerExecution
    });
    return new(_workflowRepository, _agentRepository, _executionRepository, _llmKeyResolver,
      _userRepository, _activityContextResolver, _lifecycle, _stepRuntime,
      new CliConcurrencyLimiter(options), _gateRepository, options, _logger);
  }

  private static AgentId Aid() => AgentId.CreateNew();

  private static WorkflowStepReflectionFactory.RouteSpec RouteTo(int targetOrder, string value)
    => new("scope", EWorkflowRouteOperator.Contains, value, targetOrder, false);

  /// <summary>Bifurcacao (1 -> 2 e 3) convergindo no Join (4), depois o step 5.</summary>
  private WorkflowAggregate BifurcationToJoin(bool parallelFanOut)
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), routes: new[] { RouteTo(2, "backend"), RouteTo(3, "frontend") }),
      WorkflowStepReflectionFactory.CreateStep(2, Aid(), nextStepOnSuccess: 4),
      WorkflowStepReflectionFactory.CreateStep(3, Aid(), nextStepOnSuccess: 4),
      WorkflowStepReflectionFactory.CreateStep(4, Aid(), stepType: EStepType.Join, joinPolicy: EJoinPolicy.AllOf, nextStepOnSuccess: 5),
      WorkflowStepReflectionFactory.CreateStep(5, Aid()));

    if (parallelFanOut)
      workflow.Update("wf", "desc", useRAG: true, enableCheckpoints: true, parallelFanOut: true);

    return workflow;
  }

  /// <summary>Step 1 emite backend+frontend; os ramos 2 e 3 medem a concorrencia
  /// real (entram, seguram por uma janela e saem), os demais respondem direto.</summary>
  private void ArrangeBranchesMeasureConcurrency()
  {
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci => HandleAsync(ci.Arg<WorkflowStepExecutionContext>(), ci.Arg<CancellationToken>()));
  }

  private async Task<WorkflowStepExecutionResult> HandleAsync(WorkflowStepExecutionContext context, CancellationToken ct)
  {
    var order = context.Step.Order;
    if (order == 1)
    {
      var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
      {
        ["scope"] = new[] { "backend", "frontend" }
      };
      return new WorkflowStepExecutionResult("ok", 1, 0m, new StepFieldsParseResult(fields, Array.Empty<string>()));
    }

    if (order is 2 or 3)
    {
      var now = Interlocked.Increment(ref _branchConcurrent);
      InterlockedMax(ref _branchMaxConcurrent, now);
      try { await Task.Delay(80, ct); }
      finally { Interlocked.Decrement(ref _branchConcurrent); }
      return new WorkflowStepExecutionResult($"Entrega {order}", 1, 0m);
    }

    return new WorkflowStepExecutionResult("ok", 1, 0m);
  }

  private static void InterlockedMax(ref int target, int value)
  {
    int current;
    while (value > (current = Volatile.Read(ref target)))
      Interlocked.CompareExchange(ref target, value, current);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task HumanHandoffs_ResumeBothBranchesTogether_PreserveBothApprovals_AndReviewOnce(bool adjustBackend)
  {
    var workflow = BifurcationToJoin(parallelFanOut: true);
    workflow.RequireHumanHandoffs();
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    ArrangeBranchesMeasureConcurrency();
    var sut = CreateSut(4);
    var execution = await sut.ExecuteAsync(workflow.Id, "s", "a", "c", []);
    _executionRepository.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    var actor = Guid.NewGuid();
    Assert.Equal(1, execution.PendingHumanHandoff!.StepOrder);
    execution.Approve("Implementar ambos", actor);
    await sut.ResumeAsync(execution.Id);
    Assert.Equal(2, _branchMaxConcurrent);
    Assert.Equal(2, execution.StepRuns.Count(r => r.StepOrder is 2 or 3));
    Assert.DoesNotContain(execution.StepRuns, r => r.StepOrder == 5);
    Assert.True(execution.SelectHumanHandoff(3));
    execution.Approve("Frontend conferido", actor);
    execution.RequeueForWorker();
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal(2, execution.PendingHumanHandoff!.StepOrder);
    if (adjustBackend)
    {
      execution.RequestAdjustment("Corrigir somente backend");
      await sut.ResumeAsync(execution.Id);
      Assert.DoesNotContain(execution.StepRuns, r => r.StepOrder == 5);
      Assert.Equal(2, execution.PendingHumanHandoff!.StepOrder);
      Assert.Single(execution.StepRuns.Where(r => r.StepOrder == 3));
    }
    execution.Approve("Backend conferido", actor);
    await sut.ResumeAsync(execution.Id);
    Assert.Single(execution.StepRuns.Where(r => r.StepOrder == 5));
    Assert.Equal(5, execution.PendingHumanHandoff!.StepOrder);
    var review = _stepRuntime.ReceivedCalls().Where(c => c.GetMethodInfo().Name == "ExecuteAsync")
      .Select(c => (WorkflowStepExecutionContext)c.GetArguments()[0]!).Single(c => c.Step.Order == 5);
    Assert.Contains("Entrega 2", review.PreviousOutput);
    Assert.Contains("Entrega 3", review.PreviousOutput);
    execution.Approve("Revisao conferida", actor);
    await sut.ResumeAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(4, execution.HumanHandoffApprovals.Count);
    Assert.Equal(adjustBackend ? 3 : 2, execution.StepRuns.Count(r => r.StepOrder is 2 or 3));
  }

  [Fact]
  public async Task ParallelFanOutOn_RunsBranchesConcurrently_AndJoinStaysConsistent()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(parallelFanOut: true));
    ArrangeBranchesMeasureConcurrency();
    var sut = CreateSut(maxBranchesPerExecution: 4);

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(2, _branchMaxConcurrent);
    Assert.Equal(new[] { 2, 3 }, execution.Steps.Where(s => s.StepOrder is 2 or 3).Select(s => s.StepOrder).OrderBy(x => x).ToArray());
    Assert.Single(execution.Steps.Where(s => s.StepOrder == 4));
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 5));
  }

  [Fact]
  public async Task ParallelFanOutOff_SerializesBranchClis_ToOneAtATime()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(parallelFanOut: false));
    ArrangeBranchesMeasureConcurrency();
    var sut = CreateSut(maxBranchesPerExecution: 4);

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(1, _branchMaxConcurrent);
    Assert.Single(execution.Steps.Where(s => s.StepOrder == 4));
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 5));
  }

  [Fact]
  public async Task ParallelFanOutOn_FailureInOneBranch_DoesNotOrphanTheOther()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>())
      .Returns(BifurcationToJoin(parallelFanOut: true));
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        if (order == 1)
        {
          var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
          {
            ["scope"] = new[] { "backend", "frontend" }
          };
          return Task.FromResult(new WorkflowStepExecutionResult("ok", 1, 0m, new StepFieldsParseResult(fields, Array.Empty<string>())));
        }
        if (order == 2)
          throw new InvalidOperationException("branch 2 boom");
        return Task.FromResult(new WorkflowStepExecutionResult("ok", 1, 0m));
      });
    var sut = CreateSut(maxBranchesPerExecution: 4);

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Contains(3, execution.Steps.Select(s => s.StepOrder));
  }
}
