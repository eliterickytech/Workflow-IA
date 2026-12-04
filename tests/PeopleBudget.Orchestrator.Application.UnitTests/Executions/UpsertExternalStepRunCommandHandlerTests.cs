using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

/// <summary>
/// Etapa reportada pela sessao do harness (hook <c>usage_tracker</c>). O hook reenvia sempre o
/// acumulado, entao o handler precisa gravar com semantica de set: o mesmo envio duas vezes nao
/// pode dobrar os totais da execucao.
/// </summary>
public class UpsertExternalStepRunCommandHandlerTests
{
  private readonly IWorkflowExecutionRepository _repo = Substitute.For<IWorkflowExecutionRepository>();
  private readonly ILogger<UpsertExternalStepRunCommandHandler> _logger =
    Substitute.For<ILogger<UpsertExternalStepRunCommandHandler>>();

  private UpsertExternalStepRunCommandHandler Handler() => new(_repo, _logger);

  private static WorkflowExecution HarnessExecution()
    => WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "RIC-1 - Titulo", "harness", DateTime.UtcNow);

  private void Stub(WorkflowExecution execution)
    => _repo.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);

  private static UpsertExternalStepRunCommand Report(
    Guid executionId, int tokens, string agent = "Harness", int? turnIndex = null, int? turns = 4)
    => new(executionId, agent, 1, turnIndex,
      DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow, tokens,
      CostUsd: null, Turns: turns, OutputSummary: "Read x2, Edit x1");

  [Fact]
  public async Task ExecucaoDoWorker_Recusa()
  {
    var execution = WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "S1", "RIC-1", new List<string>());
    Stub(execution);

    await Assert.ThrowsAsync<ExternalStepRunRejectedException>(
      () => Handler().Handle(Report(execution.Id, 100), CancellationToken.None));

    await _repo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
  }

  [Fact]
  public async Task ExecucaoTerminada_Recusa()
  {
    var execution = HarnessExecution();
    execution.Complete(DateTime.UtcNow, "ok");
    Stub(execution);

    await Assert.ThrowsAsync<ExternalStepRunRejectedException>(
      () => Handler().Handle(Report(execution.Id, 100), CancellationToken.None));
  }

  [Fact]
  public async Task ExecucaoInexistente_NotFound()
  {
    await Assert.ThrowsAsync<ExecutionNotFoundException>(
      () => Handler().Handle(Report(Guid.NewGuid(), 100), CancellationToken.None));
  }

  [Fact]
  public async Task Reenvio_DoMesmoAcumulado_NaoDuplicaTotais()
  {
    var execution = HarnessExecution();
    Stub(execution);

    await Handler().Handle(Report(execution.Id, 1_000), CancellationToken.None);
    var dto = await Handler().Handle(Report(execution.Id, 1_000), CancellationToken.None);

    var run = Assert.Single(dto.StepRuns!);
    Assert.Equal(1_000, run.TokensUsed);
    Assert.Equal(1_000, dto.TotalTokens);
    Assert.Equal(4, run.Turns);
    Assert.Equal("Cli", run.ExecutionMode);
    Assert.False(run.CostReported);
    Assert.Equal("Read x2, Edit x1", run.OutputSummary);
    Assert.NotNull(run.EndedAt);
  }

  [Fact]
  public async Task AcumuladoMaior_SomaSoADiferenca()
  {
    var execution = HarnessExecution();
    Stub(execution);

    await Handler().Handle(Report(execution.Id, 1_000), CancellationToken.None);
    var dto = await Handler().Handle(Report(execution.Id, 1_500), CancellationToken.None);

    Assert.Equal(1_500, Assert.Single(dto.StepRuns!).TokensUsed);
    Assert.Equal(1_500, dto.TotalTokens);
  }

  [Fact]
  public async Task SessaoESubagente_SaoEtapasSeparadas()
  {
    var execution = HarnessExecution();
    Stub(execution);

    await Handler().Handle(Report(execution.Id, 1_000), CancellationToken.None);
    await Handler().Handle(Report(execution.Id, 300, agent: "Explore", turnIndex: 1), CancellationToken.None);
    var dto = await Handler().Handle(Report(execution.Id, 300, agent: "Explore", turnIndex: 1), CancellationToken.None);

    Assert.Equal(2, dto.StepRuns!.Count);
    Assert.Equal(1_300, dto.TotalTokens);
    Assert.Equal("Running", dto.Status);
  }

  [Theory]
  [InlineData("", 10)]
  [InlineData("Harness", -1)]
  public async Task EtapaInvalida_RecusaComArgumento(string agent, int tokens)
  {
    var execution = HarnessExecution();
    Stub(execution);

    await Assert.ThrowsAsync<ArgumentException>(
      () => Handler().Handle(Report(execution.Id, tokens, agent), CancellationToken.None));
  }

  [Fact]
  public void RecordStep_SemTokensNemSaida_NaoViraComando()
  {
    var id = Guid.NewGuid().ToString();

    Assert.Null(UpsertExternalStepRunCommand.FromRecordStep(id, "Dev", 1, 0, 0, ""));
    Assert.Null(UpsertExternalStepRunCommand.FromRecordStep("nao-e-guid", "Dev", 1, 10, 0, "x"));
    Assert.Null(UpsertExternalStepRunCommand.FromRecordStep(id, "Dev", -1, 10, 0, "x"));

    var command = UpsertExternalStepRunCommand.FromRecordStep(id, "Dev", 2, 10, 0, "saida");
    Assert.NotNull(command);
    Assert.Null(command!.CostUsd);
    Assert.Equal(10, command.TokensUsed);
  }

  [Fact]
  public async Task NaoMedido_GravaOMarcadorETokensDesconhecidos_DistintoDeZeroMedido()
  {
    var execution = HarnessExecution();
    Stub(execution);

    await Handler().Handle(Report(execution.Id, 0) with
    {
      Usage = new StepRunUsageDetail(Source: "copilot-session-state", NotMeasured: true),
    }, CancellationToken.None);
    await Handler().Handle(Report(execution.Id, 0, agent: "Explore", turnIndex: 1) with
    {
      Usage = new StepRunUsageDetail(0, 0, 0, 0, "claude-transcript"),
    }, CancellationToken.None);

    var notMeasured = execution.StepRuns.Single(r => r.AgentName == "Harness");
    var zero = execution.StepRuns.Single(r => r.AgentName == "Explore");
    Assert.True(notMeasured.TokensNotMeasured);
    Assert.Equal("copilot-session-state", notMeasured.UsageSource);
    Assert.False(zero.TokensNotMeasured);
    Assert.Equal(0, zero.TokensUsed);
    Assert.Equal(0, execution.TotalTokens);
  }

  [Fact]
  public async Task Medido_GravaAQuebraEAFonte()
  {
    var execution = HarnessExecution();
    Stub(execution);

    await Handler().Handle(Report(execution.Id, 75498) with
    {
      ApiDurationMs = 1716,
      Usage = new StepRunUsageDetail(25588, 246, 49664, 0, "codex-rollout"),
    }, CancellationToken.None);

    var run = Assert.Single(execution.StepRuns);
    Assert.Equal(75498, run.TokensUsed);
    Assert.Equal((25588L, 246L, 49664L, 0L), (run.InputTokens!.Value, run.OutputTokens!.Value, run.CacheReadTokens!.Value, run.CacheWriteTokens!.Value));
    Assert.Equal("codex-rollout", run.UsageSource);
    Assert.False(run.TokensEstimated);
    Assert.Equal(75498, execution.TotalTokens);
  }
}
