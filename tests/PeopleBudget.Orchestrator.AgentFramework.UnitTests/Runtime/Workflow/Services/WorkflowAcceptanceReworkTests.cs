using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Services;

public partial class WorkflowStepRuntimeServiceTests
{
  [Fact]
  public async Task PlanApprovalPausesBeforeReworkAndIgnoresDeferredCaAfterHumanApproval()
  {
    var context = AcceptanceContext();
    var scope = new ExecutionChecklistDto(context.Execution.Id, "DRH-1", "Issue", false, 1, DateTime.UtcNow,
      [new("ac-1", "Criterion", false, "CA-01", 100, false, null, null, null, InApprovedScope: false)],
      AcceptanceScope: new(Guid.NewGuid(), 1, context.Execution.StepRuns.Last().Id, DateTime.UtcNow,
        [new("ac-1", "CA-01", false), new("ac-2", "CA-02", true)], null, null, null, null));
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>()).Returns(scope);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(new AgentExecutionResult("cli", true, "Plano pronto"));
    var sut = AcceptanceSut();
    var pending = await sut.ExecuteAsync(context, default);
    Assert.NotNull(pending.AcceptanceScopeApproval);
    Assert.DoesNotContain(context.Execution.Actions, action => action.ActionType == "checklist.acceptance-rework");
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>()).Returns(scope with
      { AcceptanceScope = scope.AcceptanceScope! with { ApprovedAt = DateTime.UtcNow, ApprovedBy = Guid.NewGuid(), ApprovedCriterionIds = ["ac-2"] } });
    var approved = await sut.ExecuteAsync(context, default);
    Assert.Null(approved.AcceptanceScopeApproval);
    await _backendResolver.Received(2).ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
    Assert.DoesNotContain(context.Execution.Actions, action => action.ActionType == "checklist.acceptance-rework");
  }

  private readonly IExecutionChecklistService _checklist = Substitute.For<IExecutionChecklistService>();
  private readonly IPromptTemplateRepository _templates = Substitute.For<IPromptTemplateRepository>();

  private WorkflowStepRuntimeService AcceptanceSut(decimal costLimit = 0)
  {
    _templates.GetByNameAsync(AgentPromptTemplateNames.AcceptanceCriteriaRework, Arg.Any<CancellationToken>())
      .Returns(PromptTemplate.Create("rework", "Retome {{PendingCriteria}} na execucao {{ExecutionId}} antes do passo 3.", Guid.NewGuid()));
    return new(_composer, _backendResolver, _mcpToolCatalog, _mcpClient, _groupChatExecutor,
      budget: Microsoft.Extensions.Options.Options.Create(new ExecutionBudgetOptions { MaxExecutionCostUsd = costLimit }), promptTemplates: _templates, checklist: _checklist);
  }

  private static WorkflowStepExecutionContext AcceptanceContext()
  {
    var context = Context(NormalStep()) with { Agent = Agent.Create("ExpertDeveloper", "Dev", Guid.NewGuid()) };
    context.Execution.StartStepRun(null, "ExpertDeveloper", context.Step.Order);
    return context;
  }

  private static ExecutionChecklistDto AcceptanceChecklist(Guid id, bool ca1 = false, bool ca2 = true)
    => new(id, "DRH-1", "Issue", ca1 && ca2, ca1 ? 0 : 1, DateTime.UtcNow,
      [new("ac-1", "Criterion", false, "CA-01: repetir exportacao", 100, ca1, null, null, null),
       new("ac-2", "Criterion", false, "CA-02: aguardar centros", 101, ca2, null, null, null)]);

  [Fact]
  public async Task PendingCaIsResumedInSameRunBeforeFinalOutputAndUsageIncludesRework()
  {
    var context = AcceptanceContext();
    var run = Assert.Single(context.Execution.StepRuns);
    var pending = true;
    var requests = new List<AgentExecutionRequest>();
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>()).Returns(_ => AcceptanceChecklist(context.Execution.Id, !pending));
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
    {
      requests.Add(call.Arg<AgentExecutionRequest>());
      if (requests.Count == 2) pending = false;
      return new AgentExecutionResult("cli", true, requests.Count == 1 ? "Entrega sem CA-01" : "CA-01 comprovado",
        Usage: new CliUsage(100, 50, 0, 0, 1m), UsageSource: "cli:claude");
    });
    var result = await AcceptanceSut(10m).ExecuteAsync(context, default);
    Assert.Equal("CA-01 comprovado", result.Output);
    Assert.Equal(2, requests.Count);
    var prompt = requests[1].Composed.Messages.Last().Text;
    Assert.Contains("[ac-1] CA-01", prompt);
    Assert.DoesNotContain("CA-02", prompt);
    Assert.Equal(new[] { 10m, 9m }, requests.Select(r => r.RemainingBudgetUsd!.Value));
    Assert.All(requests, request => { Assert.Equal(context.Execution.Id, request.ExecutionId); Assert.Same(context.Step, request.Step); });
    Assert.Same(run, Assert.Single(context.Execution.StepRuns));
    Assert.Equal(300, result.TokensUsed);
    Assert.Equal(2m, result.CostUsd);
    Assert.Single(context.Execution.Actions, a => a.ActionType == "checklist.acceptance-rework");
  }

  [Fact]
  public async Task RechecksAllCriteriaAfterEachCorrectionAndTargetsRemainingCa()
  {
    var context = AcceptanceContext();
    var calls = 0;
    var prompts = new List<string>();
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>())
      .Returns(_ => AcceptanceChecklist(context.Execution.Id, ca1: calls >= 2, ca2: calls >= 3));
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
    {
      calls++;
      prompts.Add(call.Arg<AgentExecutionRequest>().Composed.Messages.Last().Text!);
      return new AgentExecutionResult("cli", true, "resultado");
    });
    await AcceptanceSut().ExecuteAsync(context, default);
    Assert.Equal(3, calls);
    Assert.Contains("ac-1", prompts[1]);
    Assert.Contains("ac-2", prompts[1]);
    Assert.DoesNotContain("ac-1", prompts[2]);
    Assert.Contains("ac-2", prompts[2]);
  }

  [Fact]
  public async Task ExternalImpedimentHasBoundedReworkAndReturnsPendingToHumanWithoutNewRun()
  {
    var context = AcceptanceContext();
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>()).Returns(AcceptanceChecklist(context.Execution.Id));
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("cli", true, "Falta acesso integrado; CA-01 continua pendente."));
    var result = await AcceptanceSut().ExecuteAsync(context, default);
    await _backendResolver.Received(3).ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
    Assert.Contains("pendente", result.Output);
    Assert.Single(context.Execution.StepRuns);
    Assert.Contains(context.Execution.Actions, action => action.ActionType == "checklist.acceptance-rework" && action.Error?.Contains("Limite") == true);
  }

  [Theory]
  [InlineData("ExpertDeveloper", true)]
  [InlineData("CodeReviewer", false)]
  public async Task CompleteCriteriaOrAnotherAgentDoNotRepeatDevelopment(string agent, bool complete)
  {
    var context = AcceptanceContext() with { Agent = Agent.Create(agent, "Agent", Guid.NewGuid()) };
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>()).Returns(AcceptanceChecklist(context.Execution.Id, complete));
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(new AgentExecutionResult("cli", true, "ok"));
    await AcceptanceSut().ExecuteAsync(context, default);
    await _backendResolver.Received(1).ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ReworkRespectsAlreadyConsumedBudget()
  {
    var context = AcceptanceContext();
    _checklist.EnsureAsync(context.Execution.Id, Arg.Any<CancellationToken>()).Returns(AcceptanceChecklist(context.Execution.Id));
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("cli", true, "pendente", Usage: new CliUsage(100, 50, 0, 0, 1m)));
    await AcceptanceSut(1m).ExecuteAsync(context, default);
    await _backendResolver.Received(1).ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
    Assert.Contains(context.Execution.Actions, action => action.Error?.Contains("Orcamento") == true);
  }
}
