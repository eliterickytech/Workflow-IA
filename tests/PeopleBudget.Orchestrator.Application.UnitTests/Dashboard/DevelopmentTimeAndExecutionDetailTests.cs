using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Dashboard;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Dashboard;

/// <summary>
/// Painel Workflow: grafico "Tempo de desenvolvimento" (tempo dos agentes x tempo dos hooks
/// das ultimas execucoes) e o drawer "Visualizar" da grade "Atividades do periodo".
/// </summary>
public class DevelopmentTimeAndExecutionDetailTests
{
  private static readonly DateTime T0 = new(2026, 1, 5, 10, 0, 0, DateTimeKind.Utc);

  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IHookEventRepository _hookEvents = Substitute.For<IHookEventRepository>();
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ISquadRepository _squads = Substitute.For<ISquadRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  /// <summary>Sem corte de equipe e com todos os projetos visiveis. O escopo de equipe
  /// precisa ser null EXPLICITO: o NSubstitute devolveria colecao vazia, que significa
  /// "nao ve nada".</summary>
  private void AllScope()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
  }

  private void StubList(params WorkflowExecutionAggregate[] items)
  {
    IReadOnlyList<WorkflowExecutionAggregate> list = items.ToList();
    _executions.ListAsync(
        Arg.Any<EExecutionStatus?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(),
        Arg.Any<DateTime?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<Guid?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns((list, list.Count));
  }

  private static WorkflowExecutionAggregate Exec(
    string activityName, DateTime startedAt, Guid? activityId = null, string? ownerUserId = null, Guid? projectId = null)
    => WorkflowExecutionAggregate.RegisterTracking(
      WorkflowId.CreateNew(), activityId ?? Guid.NewGuid(), activityName, "sdd-simple", startedAt,
      ownerUserId: ownerUserId, projectId: projectId);

  private static HookEvent Hook(string name, WorkflowExecutionAggregate execution, int durationMs)
    => HookEvent.Create(
      name, "ok", null, null, T0, T0.AddMilliseconds(durationMs), execution.Id.ToString(), null, null);

  private GetDevelopmentTimeQueryHandler NewDevelopmentTimeHandler()
    => new(_executions, _hookEvents, _activities, _currentUser);

  private GetDashboardExecutionDetailQueryHandler NewDetailHandler()
    => new(_executions, _hookEvents, _users, _squads, _currentUser);

  [Fact]
  public void AgentElapsed_IsUnionOfStepRunIntervals_NotTheirSum()
  {
    var exec = Exec("DRH-1 - Uniao", T0);
    exec.StartStepRun(null, "Dev", 1, T0);
    exec.EndStepRun(null, "Dev", 1, T0.AddMinutes(10), 600);
    exec.StartStepRun(null, "Reviewer", 2, T0.AddMinutes(5));
    exec.EndStepRun(null, "Reviewer", 2, T0.AddMinutes(20), 900);
    exec.StartStepRun(null, "Qa", 3, T0.AddMinutes(30));
    exec.EndStepRun(null, "Qa", 3, T0.AddMinutes(35), 300);
    exec.Complete(T0.AddMinutes(40), "OK");

    var agentMs = ExecutionTimeCalculator.AgentElapsedMs(exec, T0.AddHours(5));

    Assert.Equal(25 * 60_000L, agentMs);
  }

  [Fact]
  public void AgentElapsed_OpenStepOfRunningExecution_CountsUntilNow()
  {
    var now = T0.AddMinutes(30);
    var exec = Exec("DRH-2 - Aberta", T0);
    exec.StartStepRun(null, "Dev", 1, T0.AddMinutes(20));

    Assert.Equal(10 * 60_000L, ExecutionTimeCalculator.AgentElapsedMs(exec, now));
  }

  [Fact]
  public void HookElapsed_SumsDurationOfEvents()
  {
    var exec = Exec("DRH-3 - Hooks", T0);

    var total = ExecutionTimeCalculator.HookElapsedMs(new[] { Hook("a", exec, 1200), Hook("b", exec, 300) });

    Assert.Equal(1500L, total);
  }

  [Fact]
  public async Task DevelopmentTime_AggregatesAgentAndHookTimePerExecution_InTeamScope()
  {
    var squadId = Guid.NewGuid();
    var teamActivity1 = Guid.NewGuid();
    var teamActivity2 = Guid.NewGuid();
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(new[] { squadId }));
    _activities.GetIdsBySquadsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<Guid> { teamActivity1, teamActivity2 });

    var older = Exec("DRH-1 - Primeira", T0, teamActivity1);
    older.StartStepRun(null, "Dev", 1, T0);
    older.EndStepRun(null, "Dev", 1, T0.AddMinutes(30), 1800);
    older.Complete(T0.AddMinutes(31), "OK");

    var newer = Exec("DRH-2 - Segunda", T0.AddHours(1), teamActivity2);
    newer.StartStepRun(null, "Dev", 1, T0.AddHours(1));
    newer.EndStepRun(null, "Dev", 1, T0.AddHours(1).AddMinutes(20), 1200);

    var otherTeam = Exec("DRH-9 - Outra equipe", T0.AddHours(2));

    StubList(otherTeam, newer, older);
    _hookEvents.ListByExecutionsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new List<HookEvent>
      {
        Hook("check_workspace", older, 1500),
        Hook("check_workspace", older, 1500),
        Hook("session_context", newer, 500),
        Hook("session_context", otherTeam, 9999),
      });

    var res = await NewDevelopmentTimeHandler().Handle(new GetDevelopmentTimeQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(2, res.Items.Count);
    var first = res.Items[0];
    Assert.Equal(newer.Id.ToString(), first.ExecutionId);
    Assert.Equal("DRH-2 · Segunda", first.Issue);
    Assert.Equal("Running", first.Status);
    Assert.Equal(20 * 60_000L, first.AgentMs);
    Assert.Equal(500L, first.HookMs);
    Assert.Equal(1, first.HookCount);

    var second = res.Items[1];
    Assert.Equal("DRH-1", second.IssueKey);
    Assert.Equal("Primeira", second.IssueTitle);
    Assert.Equal("Completed", second.Status);
    Assert.Equal(30 * 60_000L, second.AgentMs);
    Assert.Equal(3000L, second.HookMs);
    Assert.Equal(2, second.HookCount);

    await _executions.Received(1).ListAsync(
      Arg.Any<EExecutionStatus?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
      1, 100, Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>());
    await _hookEvents.Received(1).ListByExecutionsAsync(
      Arg.Is<IReadOnlyCollection<string>>(ids => ids.Count == 2
        && ids.Contains(newer.Id.ToString()) && ids.Contains(older.Id.ToString())),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DevelopmentTime_WithoutTeamCut_TakesTheTenMostRecent()
  {
    AllScope();
    var execs = Enumerable.Range(0, 12)
      .Select(i => Exec($"DRH-{i} - T{i}", T0.AddMinutes(i)))
      .ToArray();
    StubList(execs);
    _hookEvents.ListByExecutionsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new List<HookEvent>());

    var res = await NewDevelopmentTimeHandler().Handle(
      new GetDevelopmentTimeQuery(null, OwnerUserId: "owner-1"), CancellationToken.None);

    Assert.Equal(10, res.Items.Count);
    Assert.Equal(execs[11].Id.ToString(), res.Items[0].ExecutionId);
    Assert.All(res.Items, i => Assert.Equal(0L, i.HookMs));
    await _executions.Received(1).ListAsync(
      Arg.Any<EExecutionStatus?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
      1, 10, "owner-1", Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DevelopmentTime_NoVisibleProject_ReturnsEmptyWithoutQuerying()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.None);

    var res = await NewDevelopmentTimeHandler().Handle(new GetDevelopmentTimeQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(res.Items);
    await _executions.DidNotReceiveWithAnyArgs().ListAsync(
      default, default, default, default, default, default, default, default, default, default, default);
  }

  [Fact]
  public async Task Detail_GroupsHooksByNameAndResolvesOwnerAndSquad()
  {
    AllScope();
    var projectId = Guid.NewGuid();
    var squad = SquadAggregate.Create("Squad Alpha", "alpha", null, Guid.NewGuid(), new ProjectId(projectId));
    var membership = UserProjectMembership.Create(
      new ProjectId(projectId), "ana@x", null, null, "Ana Souza", null, new List<SquadId> { squad.Id });
    var owner = UserAggregate.CreateWithMembership(membership);
    _users.GetByIdAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
    _squads.GetByIdAsync(squad.Id, Arg.Any<CancellationToken>()).Returns(squad);

    var exec = Exec("DRHOPERACAO-691 - [Hotfix] Ajuste", T0, ownerUserId: owner.Id.Value.ToString(), projectId: projectId);
    exec.StartStepRun(null, "Dev", 1, T0);
    exec.EndStepRun(null, "Dev", 1, T0.AddMinutes(15), 900);
    _executions.GetByIdAsync(exec.Id, Arg.Any<CancellationToken>()).Returns(exec);
    _hookEvents.ListByExecutionAsync(exec.Id.ToString(), Arg.Any<CancellationToken>())
      .Returns(new List<HookEvent>
      {
        Hook("check_workspace", exec, 60_000),
        Hook("CHECK_WORKSPACE", exec, 120_000),
        Hook("session_context", exec, 30_000),
      });

    var dto = await NewDetailHandler().Handle(new GetDashboardExecutionDetailQuery(exec.Id), CancellationToken.None);

    Assert.NotNull(dto);
    Assert.Equal("DRHOPERACAO-691 · [Hotfix] Ajuste", dto!.Issue);
    Assert.Equal("sdd-simple", dto.WorkflowName);
    Assert.Equal(T0, dto.StartedAt);
    Assert.Null(dto.CompletedAt);
    Assert.Equal("Ana Souza", dto.UserName);
    Assert.Equal("Squad Alpha", dto.Squad);
    Assert.Equal(15 * 60_000L, dto.AgentMs);
    Assert.Equal(2, dto.Hooks.Count);
    Assert.Equal("check_workspace", dto.Hooks[0].HookName);
    Assert.Equal(2, dto.Hooks[0].Count);
    Assert.Equal(180_000L, dto.Hooks[0].TotalMs);
    Assert.Equal(210_000L, dto.HookTotalMs);
    Assert.Equal(3, dto.HookTotalCount);
  }

  /// <summary>Painel por projeto: o nao-admin abre o drawer de execucao de OUTRO usuario do
  /// projeto ativo — o drawer nao recorta mais pelo dono.</summary>
  [Fact]
  public async Task Detail_NonAdmin_OpensExecutionOfAnotherUserInTheActiveProject()
  {
    var projectId = Guid.NewGuid();
    _currentUser.GetProjectScopeAsync(projectId, Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectId }));
    var exec = Exec("DRH-1 - X", T0, ownerUserId: Guid.NewGuid().ToString(), projectId: projectId);
    _executions.GetByIdAsync(exec.Id, Arg.Any<CancellationToken>()).Returns(exec);
    _hookEvents.ListByExecutionAsync(exec.Id.ToString(), Arg.Any<CancellationToken>()).Returns(new List<HookEvent>());

    var dto = await NewDetailHandler().Handle(
      new GetDashboardExecutionDetailQuery(exec.Id, projectId), CancellationToken.None);

    Assert.NotNull(dto);
    Assert.Equal(exec.Id.ToString(), dto!.ExecutionId);
  }

  /// <summary>Execucao de outro projeto (mesmo acessivel ao usuario) responde 404 quando o
  /// projeto ativo e outro.</summary>
  [Fact]
  public async Task Detail_ExecutionOfAnotherProject_ReturnsNull()
  {
    var activeProject = Guid.NewGuid();
    _currentUser.GetProjectScopeAsync(activeProject, Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { activeProject }));
    var exec = Exec("DRH-1 - X", T0, projectId: Guid.NewGuid());
    _executions.GetByIdAsync(exec.Id, Arg.Any<CancellationToken>()).Returns(exec);

    var dto = await NewDetailHandler().Handle(
      new GetDashboardExecutionDetailQuery(exec.Id, activeProject), CancellationToken.None);

    Assert.Null(dto);
  }

  [Fact]
  public async Task Detail_ProjectOutOfScope_ReturnsNull()
  {
    var exec = Exec("DRH-1 - X", T0, projectId: Guid.NewGuid());
    _executions.GetByIdAsync(exec.Id, Arg.Any<CancellationToken>()).Returns(exec);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { Guid.NewGuid() }));

    var dto = await NewDetailHandler().Handle(new GetDashboardExecutionDetailQuery(exec.Id), CancellationToken.None);

    Assert.Null(dto);
  }

  [Fact]
  public async Task Detail_Missing_ReturnsNull()
  {
    AllScope();
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecutionAggregate?)null);

    var dto = await NewDetailHandler().Handle(new GetDashboardExecutionDetailQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Null(dto);
  }
}
