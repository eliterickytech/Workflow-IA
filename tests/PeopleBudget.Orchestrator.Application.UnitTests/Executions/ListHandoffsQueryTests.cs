using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

/// <summary>
/// Tela "Handoff e Tokens": a passagem de bastao entre etapas montada a partir dos stepRuns da
/// execucao (turnos agrupados, retorno de loop, entrega aguardando a proxima etapa) e o escopo
/// da consulta.
/// </summary>
public class ListHandoffsQueryTests
{
  [Fact]
  public void CodeReviewerHandoffUsesTheCanonicalReportEvenWithoutAConfiguredPath()
  {
    var wf = WorkflowAggregate.Create("Review", "d", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
    wf.AddStep(AgentId.CreateNew(), "CodeReviewer", 1);
    var exec = WorkflowExecution.Start(wf.Id, "s", "RIC-282", "c", []);
    var deliverables = Path.Combine("data", "workflowai", "out", "RIC-282");
    exec.SetWorkspace(new ExecutionWorkspaceInfo("root", "source", "repo", "branch", "temporary", "logs", deliverables));
    exec.StartStepRun(null, "CodeReviewer", 1, T0);
    exec.EndStepRun(null, "CodeReviewer", 1, T0.AddMinutes(1), 60);
    exec.Complete(T0.AddMinutes(1), "review");
    var handoff = Assert.Single(ListHandoffsQueryHandler.Build(exec, wf));
    Assert.Equal(Path.Combine(deliverables, "code-review.md"), handoff.ArtifactPath);
  }

  private static readonly DateTime T0 = new(2026, 1, 5, 10, 0, 0, DateTimeKind.Utc);

  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private ListHandoffsQueryHandler NewHandler() => new(_executions, _workflows, _activities, _currentUser);

  /// <summary>Todos os projetos e sem corte de equipe (null EXPLICITO: vazio seria "nada").</summary>
  private void AllScope()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
  }

  private void StubList(params WorkflowExecution[] items)
  {
    IReadOnlyList<WorkflowExecution> list = items.ToList();
    _executions.ListAsync(
        Arg.Any<EExecutionStatus?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(),
        Arg.Any<DateTime?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<Guid?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns((list, list.Count));
  }

  private static WorkflowAggregate NewWorkflow()
  {
    var wf = WorkflowAggregate.Create("SDD", "d", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    wf.AddStep(new AgentId(Guid.NewGuid()), "ProductOwner", 1, requiresApproval: true,
      outputArtifactPath: "{Activity}/contexto.md");
    wf.AddStep(new AgentId(Guid.NewGuid()), "RoundtableFacilitator", 2);
    wf.AddStep(new AgentId(Guid.NewGuid()), "ExpertDeveloper", 3);
    return wf;
  }

  private static WorkflowExecution Exec(WorkflowAggregate wf, string activityName = "DRH-1 - Titulo")
  {
    var exec = WorkflowExecution.RegisterTracking(wf.Id, Guid.NewGuid(), activityName, wf.Name, T0);
    exec.SnapshotPlan(wf.Steps);
    return exec;
  }

  private static void Step(WorkflowExecution exec, string agent, int order, DateTime start, int minutes,
    int tokens, decimal cost = 0m, int? turn = null, string? summary = null)
  {
    exec.StartStepRun(null, agent, order, start, turnIndex: turn);
    exec.EndStepRun(null, agent, order, start.AddMinutes(minutes), minutes * 60, summary, tokens, cost, turn);
  }

  [Fact]
  public void Build_CompletedExecution_ChainsStepsAndClosesWithFinalHandoff()
  {
    var wf = NewWorkflow();
    var exec = Exec(wf);
    exec.SetWorkspace(new ExecutionWorkspaceInfo("/root", "/src", "/repo", "DRH-1", "/artifacts", "/logs", "/out"));
    Step(exec, "ProductOwner", 1, T0, 10, 1_000, 0.5m, summary: "contexto pronto");
    Step(exec, "RoundtableFacilitator", 2, T0.AddMinutes(15), 5, 2_000);
    Step(exec, "ExpertDeveloper", 3, T0.AddMinutes(20), 30, 4_000);
    exec.Complete(T0.AddMinutes(51), "OK");

    var handoffs = ListHandoffsQueryHandler.Build(exec, wf);

    Assert.Equal(3, handoffs.Count);
    var first = handoffs[0];
    Assert.Equal("ProductOwner", first.FromAgent);
    Assert.Equal("RoundtableFacilitator", first.ToAgent);
    Assert.Equal("forward", first.Kind);
    Assert.Equal("delivered", first.Status);
    Assert.True(first.RequiresApproval);
    Assert.Equal(1_000, first.Tokens);
    Assert.Equal(0.5m, first.CostUsd);
    Assert.Equal(300, first.WaitSeconds);
    Assert.Equal("contexto pronto", first.OutputSummary);
    Assert.Equal(Path.Combine("/out", "DRH-1/contexto.md"), first.ArtifactPath);
    Assert.Equal("DRH-1", first.IssueKey);

    var last = handoffs[2];
    Assert.Equal("final", last.Kind);
    Assert.Equal("closed", last.Status);
    Assert.Null(last.ToAgent);
    Assert.Equal(4_000, last.Tokens);
  }

  [Fact]
  public void Build_RoundtableTurns_AreOneDeliveryWithSummedTokens()
  {
    var wf = NewWorkflow();
    var exec = Exec(wf);
    Step(exec, "ProductOwner", 1, T0, 5, 100);
    Step(exec, "ProductOwner", 2, T0.AddMinutes(6), 2, 300, turn: 1);
    Step(exec, "SystemsArchitect", 2, T0.AddMinutes(9), 2, 500, turn: 2);
    Step(exec, "ExpertDeveloper", 3, T0.AddMinutes(12), 5, 700);

    var handoffs = ListHandoffsQueryHandler.Build(exec, wf);

    var roundtable = Assert.Single(handoffs, h => h.FromStepOrder == 2);
    Assert.Equal("RoundtableFacilitator", roundtable.FromAgent);
    Assert.Equal(2, roundtable.Runs);
    Assert.Equal(800, roundtable.Tokens);
    Assert.Equal(new[] { "ProductOwner", "SystemsArchitect" }, roundtable.Agents.ToArray());
    Assert.Equal("ExpertDeveloper", roundtable.ToAgent);
    Assert.Equal("RoundtableFacilitator", handoffs.Single(h => h.FromStepOrder == 1).ToAgent);
  }

  [Fact]
  public void Build_QualityLoopBack_IsReturnHandoff()
  {
    var wf = NewWorkflow();
    var exec = Exec(wf);
    Step(exec, "RoundtableFacilitator", 2, T0, 5, 100);
    Step(exec, "ExpertDeveloper", 3, T0.AddMinutes(6), 5, 200);
    Step(exec, "RoundtableFacilitator", 2, T0.AddMinutes(12), 5, 300);

    var handoffs = ListHandoffsQueryHandler.Build(exec, wf);

    var back = handoffs.Single(h => h.FromStepOrder == 3);
    Assert.Equal("return", back.Kind);
    Assert.Equal(2, back.ToStepOrder);
  }

  [Fact]
  public void Build_RunningExecution_LastDeliveryWaitsForPlannedNextStep_OpenStepIsIgnored()
  {
    var wf = NewWorkflow();
    var waiting = Exec(wf);
    Step(waiting, "ProductOwner", 1, T0, 5, 100);

    var handoff = Assert.Single(ListHandoffsQueryHandler.Build(waiting, wf));
    Assert.Equal("waiting", handoff.Status);
    Assert.Equal("forward", handoff.Kind);
    Assert.Equal("RoundtableFacilitator", handoff.ToAgent);
    Assert.Null(handoff.ReceivedAt);

    var open = Exec(wf);
    Step(open, "ProductOwner", 1, T0, 5, 100);
    open.StartStepRun(null, "RoundtableFacilitator", 2, T0.AddMinutes(6));

    var delivered = Assert.Single(ListHandoffsQueryHandler.Build(open, wf));
    Assert.Equal("delivered", delivered.Status);
  }

  [Fact]
  public void Build_FailedExecutionWithoutSuccessor_IsInterrupted()
  {
    var wf = NewWorkflow();
    var exec = Exec(wf);
    Step(exec, "ProductOwner", 1, T0, 5, 100);
    exec.Fail(T0.AddMinutes(6), "erro");

    var handoff = Assert.Single(ListHandoffsQueryHandler.Build(exec, wf));

    Assert.Equal("final", handoff.Kind);
    Assert.Equal("interrupted", handoff.Status);
  }

  [Fact]
  public async Task Handle_NoVisibleProject_ReturnsEmptyWithoutQuerying()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.None);

    var result = await NewHandler().Handle(new ListHandoffsQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(result.Items);
    Assert.Equal(0, result.Executions);
    await _executions.DidNotReceiveWithAnyArgs().ListAsync(
      default, default, default, default, default, default, default, default, default, default, default);
  }

  [Fact]
  public async Task Handle_ScopesToOwnerAndWindow_AndOrdersMostRecentFirst()
  {
    AllScope();
    var wf = NewWorkflow();
    _workflows.GetByIdAsync(wf.Id, Arg.Any<CancellationToken>()).Returns(wf);
    var older = Exec(wf, "DRH-1 - Antiga");
    Step(older, "ProductOwner", 1, T0, 5, 100);
    older.Complete(T0.AddMinutes(6), "OK");
    var newer = Exec(wf, "DRH-2 - Nova");
    Step(newer, "ProductOwner", 1, T0.AddHours(1), 5, 200);
    newer.Complete(T0.AddHours(1).AddMinutes(6), "OK");
    StubList(older, newer);

    var result = await NewHandler().Handle(new ListHandoffsQuery(null, "user-1", Days: 7), CancellationToken.None);

    Assert.Equal(7, result.Days);
    Assert.Equal(2, result.Executions);
    Assert.Equal(new[] { "DRH-2", "DRH-1" }, result.Items.Select(h => h.IssueKey).ToArray());
    Assert.Equal(Path.Combine("DRH-2/contexto.md"), result.Items[0].ArtifactPath);
    await _executions.Received(1).ListAsync(
      Arg.Is<EExecutionStatus?>(s => s == null),
      Arg.Any<string?>(),
      Arg.Any<string?>(),
      Arg.Is<DateTime?>(d => d != null && d > DateTime.UtcNow.AddDays(-8)),
      Arg.Is<DateTime?>(d => d == null),
      Arg.Is<int>(p => p == 1),
      Arg.Any<int>(),
      Arg.Is<string?>(o => o == "user-1"),
      Arg.Any<Guid?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(a => a == null),
      Arg.Any<CancellationToken>());
  }
}
