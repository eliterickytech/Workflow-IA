using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Dashboard;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Aliases de tipo p/ evitar colisao com o ultimo segmento do namespace do aggregate.
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Dashboard;

// Cobre os tres handlers do Dashboard: atividade semanal, metricas executivas
// (KPIs + agentes + ROI + adocao por squad) e o painel de atividades por usuario.
public class DashboardHandlersTests
{
  // Escopo "todos os projetos" (Admin Global): os testes de dashboard nao exercem
  // o filtro por projeto — cobrimos o escopo em ProjectScopeTests e nos handlers.
  /// <summary>Sessao sem corte algum: todos os projetos e nenhuma equipe.
  ///
  /// <para>O escopo de equipe (RIC-235) precisa ser stubado EXPLICITAMENTE como
  /// <c>null</c>. Sem isso o NSubstitute auto-substitui o
  /// <c>Task&lt;IReadOnlyCollection&lt;Guid&gt;?&gt;</c> por uma colecao vazia, e vazio
  /// nao significa "sem corte" — significa "nao ve nada". O painel voltaria zerado por
  /// um escopo que o teste nunca pediu.</para></summary>
  private static ICurrentUserService AllScope()
  {
    var cu = Substitute.For<ICurrentUserService>();
    cu.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    cu.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
    return cu;
  }

  // ---- helpers de construcao de execucoes ------------------------------------

  private static WorkflowExecutionAggregate CompletedExec(
    string workflowName, DateTime startedAt, DateTime completedAt,
    string agentName, decimal cost, int stepDuration, string ownerId, int retries = 0)
  {
    var exec = WorkflowExecutionAggregate.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-1 - Titulo", workflowName, startedAt, ownerId);
    exec.StartStepRun(null, agentName, 1, startedAt);
    exec.EndStepRun(null, agentName, 1, completedAt, stepDuration, "ok", 100, cost);
    for (var i = 0; i < retries; i++)
      exec.RecordStepRetry(null, agentName, 1, "retry");
    exec.Complete(completedAt, "OK");
    return exec;
  }

  private static WorkflowExecutionAggregate RunningExec(string workflowName, DateTime startedAt)
  {
    var exec = WorkflowExecutionAggregate.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-R - X", workflowName, startedAt);
    exec.StartStepRun(null, "Dev", 1, startedAt);
    exec.EndStepRun(null, "Dev", 1, startedAt.AddMinutes(5), 300, "ok", null, null);
    exec.StartStepRun(null, "Reviewer", 2, startedAt.AddMinutes(6));
    return exec; // continua Running: 2 stepRuns, 1 encerrado (progresso 50%).
  }

  private static WorkflowExecutionAggregate FailedExec(string workflowName, DateTime startedAt, DateTime endedAt)
  {
    var exec = WorkflowExecutionAggregate.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-F - X", workflowName, startedAt);
    exec.StartStepRun(null, "Dev", 1, startedAt);
    exec.Fail(endedAt, "boom", null);
    return exec;
  }

  private static WorkflowExecutionAggregate CancelledExec(string workflowName, DateTime startedAt)
  {
    var exec = WorkflowExecutionAggregate.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-C - X", workflowName, startedAt);
    exec.StartStepRun(null, "Dev", 1, startedAt);
    exec.Cancel();
    return exec;
  }

  private static WorkflowExecutionAggregate TrackingWithCost(DateTime startedAt, decimal cost)
  {
    var exec = WorkflowExecutionAggregate.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "DRH - X", "basic", startedAt);
    exec.EndStepRun(null, "Agent", 1, startedAt.AddMinutes(1), 60, "ok", null, cost);
    return exec;
  }

  // ==== Weekly activity =======================================================

  [Fact]
  public async Task WeeklyActivity_PlacesExecutionsOnCorrectDays()
  {
    var repo = Substitute.For<IWorkflowExecutionRepository>();
    var today = DateTime.UtcNow.Date;
    var offset = ((int)today.DayOfWeek + 6) % 7;
    var weekStart = today.AddDays(-offset);
    var previousWeekStart = weekStart.AddDays(-7);

    var current = TrackingWithCost(weekStart, 10m);
    var previous = TrackingWithCost(previousWeekStart, 5m);
    repo.GetForMetricsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowExecutionAggregate> { current, previous });
    var handler = new GetWeeklyActivityQueryHandler(
      repo, Substitute.For<IActivityRepository>(), AllScope());

    var res = await handler.Handle(new GetWeeklyActivityQuery(), CancellationToken.None);

    Assert.Equal(weekStart, res.CurrentWeekStart);
    Assert.Equal(previousWeekStart, res.PreviousWeekStart);
    Assert.Equal(7, res.Days.Count);
    Assert.Equal("Seg", res.Days[0].Label);
    Assert.Equal(weekStart, res.Days[0].Day);
    // Segunda: 1 execucao atual (custo 10) e 1 da semana anterior (custo 5).
    Assert.Equal(1, res.Days[0].Count);
    Assert.Equal(10m, res.Days[0].Cost);
    Assert.Equal(1, res.Days[0].PrevCount);
    Assert.Equal(5m, res.Days[0].PrevCost);
    Assert.Equal(1, res.Days.Sum(d => d.Count));
  }

  // ==== Dashboard metrics =====================================================

  private static GetDashboardMetricsQueryHandler NewMetricsHandler(
    IWorkflowExecutionRepository repo,
    IUserRepository userRepo,
    ISquadRepository squadRepo,
    IProjectSettingsRepository settingsRepo)
    => new(repo, userRepo, squadRepo, settingsRepo,
      AllScope(), Options.Create(new RoiOptions()));

  [Fact]
  public async Task Metrics_NoExecutions_ReturnsZeroedKpisAndExecutive()
  {
    var repo = Substitute.For<IWorkflowExecutionRepository>();
    var userRepo = Substitute.For<IUserRepository>();
    var squadRepo = Substitute.For<ISquadRepository>();
    var settingsRepo = Substitute.For<IProjectSettingsRepository>();
    repo.GetForMetricsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowExecutionAggregate>());
    // Sem ProjectId na query, o handler nem consulta as settings; cai no fallback.
    var handler = NewMetricsHandler(repo, userRepo, squadRepo, settingsRepo);

    var res = await handler.Handle(new GetDashboardMetricsQuery(), CancellationToken.None);

    Assert.Equal(0, res.Kpis.Running);
    Assert.Equal(0, res.Kpis.Completed);
    Assert.Equal(0m, res.Kpis.CostMonth);
    Assert.Equal(0, res.Kpis.AvgTimeSeconds);
    Assert.Empty(res.ByWorkflow);
    Assert.Equal(0, res.Executive.Throughput);
    Assert.Equal(0m, res.Executive.Roi);
    Assert.Empty(res.Executive.Adoption);
    Assert.Equal(0m, res.Executive.RoiBreakdown.HoursEstimated);
  }

  [Fact]
  public async Task Metrics_RichExecutions_ComputesKpisAgentsRoiAndAdoption()
  {
    var repo = Substitute.For<IWorkflowExecutionRepository>();
    var userRepo = Substitute.For<IUserRepository>();
    var squadRepo = Substitute.For<ISquadRepository>();
    var settingsRepo = Substitute.For<IProjectSettingsRepository>();
    var projectId = Guid.NewGuid();

    var now = DateTime.UtcNow;
    var startedAt = now.AddHours(-3);
    var ownerId = Guid.NewGuid().ToString();

    var execs = new List<WorkflowExecutionAggregate>
    {
      CompletedExec("basic", startedAt, now.AddHours(-2), "Architect", 1.5m, 3600, ownerId),
      CompletedExec("basic", startedAt, now.AddHours(-1), "Dev", 2.5m, 1800, ownerId, retries: 2),
      CompletedExec("middle", startedAt, now.AddMinutes(-30), "Architect", 0.5m, 900, ownerId),
      RunningExec("", startedAt),                 // workflowName vazio -> label "unknown"
      FailedExec("sdd-simple", startedAt, now),
      CancelledExec("basic", startedAt),
    };
    repo.GetForMetricsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(execs);

    // ROI vindo do project_settings do projeto (nao do fallback do appsettings).
    settingsRepo.GetByProjectAsync(projectId, Arg.Any<CancellationToken>()).Returns(new ProjectSettings
    {
      ProjectId = projectId,
      Roi = new RoiSettings
      {
        HourlyRateUsd = 100m,
        ManualHoursPerWorkflow = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
          ["basic"] = 4m,
          ["middle"] = 16m,
        }
      }
    });

    // Adocao: 1 squad e 1 usuario vinculado a ela.
    var squad = SquadAggregate.Create("Squad Alpha", "alpha", null, Guid.NewGuid());
    var membership = UserProjectMembership.Create(
      ProjectId.CreateNew(), "u@x", null, null, "User Name", null, new List<SquadId> { squad.Id });
    var user = UserAggregate.CreateWithMembership(membership);
    squadRepo.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SquadAggregate> { squad });
    userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var handler = NewMetricsHandler(repo, userRepo, squadRepo, settingsRepo);

    var res = await handler.Handle(new GetDashboardMetricsQuery(ProjectId: projectId), CancellationToken.None);

    // KPIs
    Assert.Equal(1, res.Kpis.Running);
    Assert.Equal(3, res.Kpis.Completed);
    Assert.Equal(1, res.Kpis.Failed);
    Assert.Equal(1, res.Kpis.Cancelled);
    Assert.Equal(4.5m, res.Kpis.CostMonth);
    Assert.Equal(50, res.Kpis.AvgProgress);

    // Contagem/custo por workflow (apenas Completed).
    Assert.Equal(2, res.ByWorkflow.First(x => x.Label == "basic").Count);
    Assert.Equal(1, res.ByWorkflow.First(x => x.Label == "middle").Count);
    Assert.Equal(4.0m, res.CostByWorkflow.First(x => x.Label == "basic").Value);
    Assert.Equal(0.5m, res.CostByWorkflow.First(x => x.Label == "middle").Value);

    // Agente de maior custo = Dev (2.5).
    Assert.Equal("Dev", res.TopCostAgents[0].Name);
    Assert.Equal(2.5m, res.TopCostAgents[0].Value);
    Assert.NotEmpty(res.TopSlowAgents);
    Assert.NotEmpty(res.TimePerWorkflow);
    Assert.NotEmpty(res.ActivityTimeline);

    // Executivo + ROI + adocao.
    Assert.Equal(3, res.Executive.Throughput);
    Assert.Equal(24m, res.Executive.RoiBreakdown.HoursEstimated);
    Assert.Equal(100m, res.Executive.RoiBreakdown.HourCostUsd);
    Assert.Equal(2400m, res.Executive.RoiBreakdown.HumanCostUsd);
    var adoption = Assert.Single(res.Executive.Adoption);
    Assert.Equal("Squad Alpha", adoption.Squad);
    Assert.Equal(3, adoption.Count);
    Assert.Equal(100, adoption.Pct);
  }

  /// <summary>Painel por projeto: as metricas pedem ao repositorio SO o projeto ativo, sem
  /// dono e sem corte de equipe — mesmo para quem nao e admin e tem squad.</summary>
  [Fact]
  public async Task Metrics_NonAdminWithSquad_QueriesActiveProjectWithoutOwnerOrSquadCut()
  {
    var repo = Substitute.For<IWorkflowExecutionRepository>();
    var projectId = Guid.NewGuid();
    var cu = Substitute.For<ICurrentUserService>();
    cu.GetProjectScopeAsync(projectId, Arg.Any<CancellationToken>()).Returns(ProjectScope.Of(new[] { projectId }));
    cu.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(new[] { Guid.NewGuid() }));
    var now = DateTime.UtcNow;
    var mine = CompletedExec("basic", now.AddHours(-3), now.AddHours(-2), "Dev", 1m, 60, Guid.NewGuid().ToString());
    var colleague = CompletedExec("basic", now.AddHours(-3), now.AddHours(-1), "Dev", 2m, 60, Guid.NewGuid().ToString());
    repo.GetForMetricsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowExecutionAggregate> { mine, colleague });
    var handler = new GetDashboardMetricsQueryHandler(
      repo, Substitute.For<IUserRepository>(), Substitute.For<ISquadRepository>(),
      Substitute.For<IProjectSettingsRepository>(), cu, Options.Create(new RoiOptions()));

    var res = await handler.Handle(new GetDashboardMetricsQuery(ProjectId: projectId), CancellationToken.None);

    Assert.Equal(2, res.Kpis.Completed);
    await repo.Received(2).GetForMetricsAsync(
      Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Is<string?>(o => o == null), Arg.Is<IReadOnlyCollection<Guid>?>(a => a == null),
      Arg.Is<IReadOnlyCollection<Guid>?>(ids => ids != null && ids.Count == 1 && ids.Contains(projectId)),
      Arg.Any<CancellationToken>());
    await cu.DidNotReceive().GetSquadViewScopeAsync(Arg.Any<CancellationToken>());
  }

  /// <summary>Projeto ativo fora dos acessiveis: o repositorio recebe lista VAZIA (nada
  /// visivel), nunca <c>null</c> (sem restricao).</summary>
  [Fact]
  public async Task Metrics_ProjectNotAccessible_QueriesWithEmptyProjectList()
  {
    var repo = Substitute.For<IWorkflowExecutionRepository>();
    var cu = Substitute.For<ICurrentUserService>();
    cu.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.None);
    repo.GetForMetricsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowExecutionAggregate>());
    var handler = new GetDashboardMetricsQueryHandler(
      repo, Substitute.For<IUserRepository>(), Substitute.For<ISquadRepository>(),
      Substitute.For<IProjectSettingsRepository>(), cu, Options.Create(new RoiOptions()));

    await handler.Handle(new GetDashboardMetricsQuery(ProjectId: Guid.NewGuid()), CancellationToken.None);

    await repo.Received(2).GetForMetricsAsync(
      Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Is<string?>(o => o == null), Arg.Is<IReadOnlyCollection<Guid>?>(a => a == null),
      Arg.Is<IReadOnlyCollection<Guid>?>(ids => ids != null && ids.Count == 0),
      Arg.Any<CancellationToken>());
  }

  // ==== Activity dashboard ====================================================

  private static ActivityAggregate CompletedActivity(string code, Guid createdBy, DateTime completedAt)
  {
    var act = ActivityAggregate.Create(
      code, "Titulo " + code, "desc", "S1",
      WorkflowId.CreateNew(), Guid.NewGuid(), null, createdBy, 3m);
    act.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Completed, completedAt.AddHours(-1), completedAt, createdBy);
    return act;
  }

  [Fact]
  public async Task ActivityDashboard_Admin_GroupsByUserAndResolvesNames()
  {
    var repo = Substitute.For<IActivityRepository>();
    var userRepo = Substitute.For<IUserRepository>();

    var now = DateTime.UtcNow;
    var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
    var previousMonthStart = currentMonthStart.AddMonths(-1);

    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "ric@x", null, null, "Ricardo");
    var user1 = UserAggregate.CreateWithMembership(membership);
    var user1Id = user1.Id.Value;
    var user2Id = Guid.NewGuid();

    var a1 = CompletedActivity("DRH-1", user1Id, previousMonthStart.AddDays(1)); // mes anterior
    var a2 = CompletedActivity("DRH-2", user1Id, now);                           // mes corrente
    var a3 = CompletedActivity("DRH-3", user2Id, now);                           // outro usuario

    var completed = new List<ActivityAggregate> { a1, a2, a3 };
    repo.GetCompletedSinceAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(completed);
    repo.GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(completed);
    // Apenas user1 resolve; user2 fica sem lookup (cobre o ramo user == null).
    userRepo.GetByIdAsync(Arg.Is<UserId>(u => u.Value == user1Id), Arg.Any<CancellationToken>()).Returns(user1);

    var handler = new GetActivityDashboardQueryHandler(repo, userRepo, AllScope());

    var res = await handler.Handle(new GetActivityDashboardQuery(), CancellationToken.None);

    Assert.Equal(2, res.ByUser.Count);
    var first = res.ByUser[0];
    Assert.Equal(user1Id.ToString(), first.User);
    Assert.Equal(1, first.PreviousMonth);
    Assert.Equal(1, first.CurrentMonth);
    Assert.Equal("Ricardo", first.DisplayName);
    Assert.Equal("ric@x", first.Email);
    Assert.Null(res.ByUser[1].DisplayName); // user2 nao resolvido
    Assert.Equal(3, res.Recent.Count);
    Assert.Equal("Completed", res.Recent[0].Status);
  }

  private static ActivityAggregate CompletedActivityIn(string code, Guid projectId, Guid createdBy, DateTime completedAt)
  {
    var act = ActivityAggregate.Create(
      code, "Titulo " + code, "desc", "S1",
      WorkflowId.CreateNew(), projectId, null, createdBy, 3m);
    act.AssignOwnership(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
    act.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Completed, completedAt.AddHours(-1), completedAt, createdBy);
    return act;
  }

  /// <summary>Painel por projeto: nao-admin ve as atividades de TODOS do projeto ativo (de
  /// qualquer squad), e nada de outro projeto.</summary>
  [Fact]
  public async Task ActivityDashboard_NonAdmin_SeesWholeActiveProjectAndNothingElse()
  {
    var repo = Substitute.For<IActivityRepository>();
    var userRepo = Substitute.For<IUserRepository>();
    var projectId = Guid.NewGuid();
    var otherProjectId = Guid.NewGuid();
    var cu = Substitute.For<ICurrentUserService>();
    cu.GetProjectScopeAsync(projectId, Arg.Any<CancellationToken>()).Returns(ProjectScope.Of(new[] { projectId }));
    cu.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(new[] { Guid.NewGuid() }));

    var now = DateTime.UtcNow;
    var me = Guid.NewGuid();
    var colleague = Guid.NewGuid();
    var mine = CompletedActivityIn("DRH-10", projectId, me, now);
    var theirs = CompletedActivityIn("DRH-11", projectId, colleague, now);
    var otherProject = CompletedActivityIn("DRH-99", otherProjectId, colleague, now);

    var all = new List<ActivityAggregate> { mine, theirs, otherProject };
    repo.GetCompletedSinceAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(all);
    repo.GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(all);

    var handler = new GetActivityDashboardQueryHandler(repo, userRepo, cu);

    var res = await handler.Handle(new GetActivityDashboardQuery(projectId), CancellationToken.None);

    Assert.Equal(
      new[] { me.ToString(), colleague.ToString() }.OrderBy(x => x),
      res.ByUser.Select(u => u.User).OrderBy(x => x));
    Assert.All(res.ByUser, u => Assert.Equal(1, u.CurrentMonth));
    Assert.Equal(new[] { "DRH-10", "DRH-11" }, res.Recent.Select(r => r.Code).OrderBy(x => x));
    await repo.Received(1).GetRecentAsync(50, Arg.Any<CancellationToken>());
    await cu.DidNotReceive().GetSquadViewScopeAsync(Arg.Any<CancellationToken>());
  }
}
