using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.TestCommon;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>
/// Consumo por atividade, no Mongo real (Mongo2Go): a soma de tokens e custo de TODAS as execucoes
/// da atividade, do Portal (MAF) e do harness (CLI externa), feita por agregacao no banco. E a
/// persistencia do consumo do harness pelo caminho unico de escrita (handler do
/// <c>PUT /step-runs</c> -> <c>ReportExternalStepRun</c>), lido de volta do banco.
/// </summary>
[Collection("mongo")]
public class ActivityUsageAggregationTests
{
  private readonly MongoWorkflowExecutionRepository _repository;

  public ActivityUsageAggregationTests(MongoFixture fixture)
  {
    fixture.Reset<WorkflowExecution>("executions");
    _repository = new MongoWorkflowExecutionRepository(fixture.Database, new NoOpDomainEventDispatcher());
  }

  private static WorkflowExecution PortalExecution(Guid activityId, int tokens, decimal cost, bool estimated)
  {
    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "S1", "RIC-1 - Titulo", string.Empty, [], activityId: activityId);
    execution.StartStepRun(Guid.NewGuid(), "Backend", 1, executionMode: "Maf");
    execution.AddStepResult(new AgentId(Guid.NewGuid()), "Backend", 1, tokens, cost, "saida");
    execution.AttributeStepRunUsage("Backend", 1, null, tokens, cost, costReported: cost > 0,
      usage: estimated ? StepRunUsageDetail.Estimate : new StepRunUsageDetail(10, 5, 0, 0, "api:openai"));
    execution.EndStepRun(null, "Backend", 1);
    return execution;
  }

  private static WorkflowExecution HarnessExecution(Guid activityId)
    => WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), activityId, "RIC-1 - Titulo", "harness", DateTime.UtcNow);

  private async Task ReportAsync(Guid executionId, int tokens, StepRunUsageDetail usage, string agent = "Harness", int step = 1)
  {
    var handler = new UpsertExternalStepRunCommandHandler(_repository, NullLogger<UpsertExternalStepRunCommandHandler>.Instance);
    await handler.Handle(new UpsertExternalStepRunCommand(
      executionId, agent, step, null, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow, tokens,
      Turns: 3, ApiDurationMs: 1716, OutputSummary: "Bash x2", Usage: usage), CancellationToken.None);
  }

  [Fact]
  public async Task SomaPortalEHarness_PorAtividade_NoBanco()
  {
    var activity = Guid.NewGuid();
    var other = Guid.NewGuid();
    var semExecucao = Guid.NewGuid();

    await _repository.AddAsync(PortalExecution(activity, 1_000, 0.25m, estimated: false));
    await _repository.AddAsync(PortalExecution(activity, 400, 0m, estimated: true));
    await _repository.AddAsync(PortalExecution(other, 99_999, 9m, estimated: false));

    var harness = HarnessExecution(activity);
    await _repository.AddAsync(harness);
    await ReportAsync(harness.Id, 75_498, new StepRunUsageDetail(25588, 246, 49664, 0, "codex-rollout"));
    await ReportAsync(harness.Id, 0, new StepRunUsageDetail(Source: "copilot-session-state", NotMeasured: true), step: 2);

    var usage = await _repository.GetUsageByActivitiesAsync([activity, other, semExecucao]);

    var summary = usage[activity];
    Assert.Equal(3, summary.ExecutionCount);
    Assert.Equal(1_000 + 400 + 75_498, summary.TotalTokens);
    Assert.Equal(0.25m, summary.TotalCostUsd);
    Assert.Equal(1, summary.TokensEstimatedSteps);
    Assert.Equal(1, summary.TokensNotMeasuredSteps);
    Assert.Equal(1 + 2, summary.CostNotReportedSteps);

    Assert.Equal(99_999, usage[other].TotalTokens);
    Assert.Equal(9m, usage[other].TotalCostUsd);
    Assert.False(usage.ContainsKey(semExecucao));
  }

  [Fact]
  public async Task SemAtividades_DevolveVazioSemConsultar()
    => Assert.Empty(await _repository.GetUsageByActivitiesAsync([]));

  [Fact]
  public async Task ConsumoDoHarness_PersisteNoMesmoModeloDoPortal()
  {
    var harness = HarnessExecution(Guid.NewGuid());
    await _repository.AddAsync(harness);

    await ReportAsync(harness.Id, 14_640, new StepRunUsageDetail(3, 5, 0, 14_632, "copilot-session-state"));
    await ReportAsync(harness.Id, 14_640, new StepRunUsageDetail(3, 5, 0, 14_632, "copilot-session-state"));
    await ReportAsync(harness.Id, 0, new StepRunUsageDetail(Source: "gemini-chat", NotMeasured: true), agent: "Gemini", step: 2);

    var saved = (await _repository.GetByIdAsync(harness.Id))!;

    Assert.Equal(14_640, saved.TotalTokens);
    var measured = saved.StepRuns.Single(r => r.AgentName == "Harness");
    Assert.Equal(14_640, measured.TokensUsed);
    Assert.Equal(3, measured.Turns);
    Assert.Equal(1716, measured.ApiDurationMs);
    Assert.Equal(3, measured.InputTokens);
    Assert.Equal(5, measured.OutputTokens);
    Assert.Equal(0, measured.CacheReadTokens);
    Assert.Equal(14_632, measured.CacheWriteTokens);
    Assert.Equal("copilot-session-state", measured.UsageSource);
    Assert.False(measured.TokensNotMeasured);
    Assert.False(measured.CostReported);

    var notMeasured = saved.StepRuns.Single(r => r.AgentName == "Gemini");
    Assert.True(notMeasured.TokensNotMeasured);
    Assert.Null(notMeasured.InputTokens);
  }

  [Fact]
  public async Task EstimativaDoPortal_PersisteMarcada()
  {
    var execution = PortalExecution(Guid.NewGuid(), 400, 0m, estimated: true);
    await _repository.AddAsync(execution);

    var run = Assert.Single((await _repository.GetByIdAsync(execution.Id))!.StepRuns);

    Assert.True(run.TokensEstimated);
    Assert.Equal(StepRunUsageDetail.EstimateSource, run.UsageSource);
    Assert.Equal(400, run.TokensUsed);
  }
}
