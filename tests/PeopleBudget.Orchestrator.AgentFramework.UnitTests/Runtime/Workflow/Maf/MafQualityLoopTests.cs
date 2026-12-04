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
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

/// <summary>
/// Loop de qualidade: verificador emite veredito, AJUSTAR volta ao step alvo com
/// feedback, MaxIterations por aresta, e escalonamento para gate ao estourar ou
/// em BLOQUEADO. Distinto do retry tecnico (MaxRetries) e do gate HITL.
/// </summary>
public class MafQualityLoopTests
{
  [Fact]
  public async Task AcceptancePlanCheckpointPausesBeforeImplementationAndResumesTheSameAgentAfterApproval()
  {
    var developer = AgentAggregate.Create("ExpertDeveloper", "Dev", Guid.NewGuid());
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(4, developer.Id, "ExpertDeveloper"),
      WorkflowStepReflectionFactory.CreateStep(5, Aid(), "CodeReviewer"));
    workflow.RequireHumanHandoffs();
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _agentRepository.GetByIdAsync(developer.Id, Arg.Any<CancellationToken>()).Returns(developer);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>()).Returns(call =>
    {
      var ctx = call.Arg<WorkflowStepExecutionContext>();
      var scope = new PeopleBudget.Orchestrator.Application.DTOs.AcceptanceScopeDto(Guid.NewGuid(), 4,
        ctx.Execution.StepRuns.Last().Id, DateTime.UtcNow,
        [new("ac-1", "CA-01", false), new("ac-2", "CA-02", true)], null, null, null, null);
      return new WorkflowStepExecutionResult("Plano pronto", 100, 0m, AcceptanceScopeApproval: scope);
    });
    var execution = await CreateSut().ExecuteAsync(workflow.Id, "s", "DRH-1", "ctx", []);
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal("acceptance-plan", execution.PendingHumanHandoff!.CheckpointKind);
    Assert.Equal(new[] { 4 }, execution.PendingHumanHandoff.NextStepOrders);
    Assert.Equal(1, execution.StepRuns.Count);
    await _lifecycle.DidNotReceive().ValidateStageChecklistAsync(Arg.Any<PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    await _gateRepository.Received(1).AddAsync(Arg.Is<PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionGate>(gate => gate.GateName == "step-4-acceptance-plan" && gate.Details!.Contains("ac-1")), Arg.Any<CancellationToken>());
    execution.Approve("Plano aprovado", Guid.NewGuid());
    _executionRepository.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("Diff do escopo aprovado conferido", 20, 0m));
    var resumed = await CreateSut().ResumeAsync(execution.Id);
    Assert.Equal(execution.Id, resumed.Id);
    Assert.Equal(EExecutionStatus.AwaitingApproval, resumed.Status);
    Assert.Equal(new[] { 5 }, resumed.PendingHumanHandoff!.NextStepOrders);
    Assert.Equal(2, resumed.StepRuns.Count);
    Assert.All(resumed.StepRuns, run => Assert.Equal("ExpertDeveloper", run.AgentName));
    Assert.Equal(120, resumed.TotalTokens);
  }

  [Theory]
  [InlineData("parecer", "ajustar", "AJUSTAR")]
  [InlineData("entrega_status", "bloqueado", "BLOQUEADO")]
  [InlineData("gates_status", "vermelho", "AJUSTAR")]
  [InlineData("veredito", "ajustes", "AJUSTAR")]
  [InlineData("veredito", "reprovado", "BLOQUEADO")]
  public async Task LegacyNegativeFieldsNeverAdvanceThroughTheDefaultRoute(string field, string value, string expected)
  {
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.Simple,
      WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew()), WorkflowStepReflectionFactory.CreateStep(2, AgentId.CreateNew()));
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(new WorkflowStepExecutionResult("pendente", 7, 0m, new StepFieldsParseResult(
        new Dictionary<string, IReadOnlyList<string>> { [field] = [value] }, [])));
    var execution = await CreateSut().ExecuteAsync(workflow.Id, "s", "DRH-1", "c", []);
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Equal(expected, execution.FinalVerdict);
    Assert.Contains(1, execution.AwaitingStepOrders);
    Assert.Single(execution.Steps);
    Assert.Equal(7, execution.TotalTokens);
    await _stepRuntime.Received(1).ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>());
    await _lifecycle.DidNotReceive().PublishDeliveryToTrackerAsync(Arg.Any<PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution>(), Arg.Any<CancellationToken>());
  }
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

  public MafQualityLoopTests()
  {
    _agentRepository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns(AgentAggregate.Create("Dev", "d", Guid.NewGuid()));
    _llmKeyResolver.ResolveAsync(Arg.Any<AgentAggregate>(), Arg.Any<PeopleBudget.Orchestrator.Domain.Aggregates.User.User?>(), Arg.Any<AiProviderId?>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedLlmConfig("key", "gpt-4o", null, "tier"));
    _activityContextResolver.ResolveAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns("ctx");
  }

  private readonly ICliConcurrencyLimiter _cliLimiter =
    new CliConcurrencyLimiter(Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()));

  private MafWorkflowExecutor CreateSut()
    => new(_workflowRepository, _agentRepository, _executionRepository, _llmKeyResolver,
           _userRepository, _activityContextResolver, _lifecycle, _stepRuntime,
           _cliLimiter, _gateRepository, Microsoft.Extensions.Options.Options.Create(new MafConcurrencyOptions()), _logger);

  private static AgentId Aid() => AgentId.CreateNew();

  private static WorkflowStepExecutionResult Emitting(string output, string? verdict)
  {
    if (verdict is null)
      return new WorkflowStepExecutionResult(output, 1, 0m);

    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
    {
      ["verdict"] = new[] { verdict }
    };
    return new WorkflowStepExecutionResult(output, 1, 0m, new StepFieldsParseResult(fields, Array.Empty<string>()));
  }

  /// <summary>
  /// Grafo: step 1 (alvo) -> step 2 (verificador) -> {rota veredito AJUSTAR volta
  /// ao 1, rota veredito ENTREGUE segue ao 3}. `verdicts` diz o que o verificador
  /// emite em cada passagem. `feedbackSeenByTarget` captura o que o alvo recebeu.
  /// </summary>
  private PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow QualityLoop(int maxIterations)
    => WorkflowStepReflectionFactory.WorkflowWith(
      EWorkflowType.FullGraph,
      WorkflowStepReflectionFactory.CreateStep(1, Aid(), nextStepOnSuccess: 2),
      WorkflowStepReflectionFactory.CreateStep(2, Aid(), routes: new[]
      {
        new WorkflowStepReflectionFactory.RouteSpec(null, EWorkflowRouteOperator.Equals, null, 1, false, EStepVerdict.Adjust, maxIterations),
        new WorkflowStepReflectionFactory.RouteSpec(null, EWorkflowRouteOperator.Equals, null, 3, false, EStepVerdict.Delivered)
      }),
      WorkflowStepReflectionFactory.CreateStep(3, Aid()));

  [Fact]
  public async Task Adjust_ReturnsToTargetWithFeedback_SecondOutputDiffers()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(QualityLoop(5));

    var feedbackSeenByTarget = new List<string?>();
    var verificadorCalls = 0;
    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var context = ci.Arg<WorkflowStepExecutionContext>();
        switch (context.Step.Order)
        {
          case 1:
            feedbackSeenByTarget.Add(context.IterationFeedback);
            return Emitting(context.IterationFeedback is null ? "draft-v1" : "draft-v2", null);
          case 2:
            verificadorCalls++;
            return Emitting($"revisao {verificadorCalls}", verificadorCalls == 1 ? "AJUSTAR" : "ENTREGUE");
          default:
            return Emitting("downstream", null);
        }
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(2, execution.Steps.Count(s => s.StepOrder == 1));
    Assert.Equal(new string?[] { null, "revisao 1" }, feedbackSeenByTarget);
    var targetOutputs = execution.Steps.Where(s => s.StepOrder == 1).Select(s => s.Output).ToList();
    Assert.Contains("draft-v1", targetOutputs);
    Assert.Contains("draft-v2", targetOutputs);
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 3));
  }

  [Fact]
  public async Task Adjust_ExceedingMaxIterations_EscalatesToGateNotFail()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(QualityLoop(2));

    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        return order == 2 ? Emitting("sempre ajustar", "AJUSTAR") : Emitting("draft", null);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Null(execution.FailureReason);
    Assert.Contains("excedeu 2 iteracoes", execution.ApprovalFeedback);
  }

  [Fact]
  public async Task Blocked_EscalatesImmediatelyWithoutConsumingIteration()
  {
    var workflow = QualityLoop(5);
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        return order == 2 ? Emitting("impedimento", "BLOQUEADO") : Emitting("draft", null);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Contains("BLOQUEADO", execution.ApprovalFeedback);
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 1));
    Assert.DoesNotContain(3, execution.Steps.Select(s => s.StepOrder));
  }

  [Fact]
  public async Task Delivered_ProceedsForward()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(QualityLoop(5));

    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        return order == 2 ? Emitting("aprovado", "ENTREGUE") : Emitting("draft", null);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 1));
    Assert.Equal(1, execution.Steps.Count(s => s.StepOrder == 3));
  }

  /// <summary>
  /// Rota AJUSTAR sem teto proprio (MaxIterations=0) passa a valer o piso
  /// <see cref="PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStepRoute.DefaultAdjustMaxIterations"/>
  /// e escala para gate (RIC-271). Antes corria ate a guarda global de 100 iteracoes de grafo
  /// e terminava em FALHA: dezenas de steps inteiros jogados fora, sem ninguem decidir nada.
  /// </summary>
  [Fact]
  public async Task Adjust_WithoutMaxIterations_EscalatesAtDefaultCeiling()
  {
    _workflowRepository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(QualityLoop(0));

    _stepRuntime.ExecuteAsync(Arg.Any<WorkflowStepExecutionContext>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var order = ci.Arg<WorkflowStepExecutionContext>().Step.Order;
        return order == 2 ? Emitting("sempre ajustar", "AJUSTAR") : Emitting("draft", null);
      });
    var sut = CreateSut();

    var execution = await sut.ExecuteAsync(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Null(execution.FailureReason);
    Assert.Contains("excedeu 3 iteracoes", execution.ApprovalFeedback);
  }
}
