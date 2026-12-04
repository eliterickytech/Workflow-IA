using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Dashboard;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using Xunit;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Dashboard;

/// <summary>Painel operacional do PROJETO ATIVO: para qualquer perfil, os KPIs, a
/// distribuicao por workflow, as concluidas por usuario e a serie semanal falam de todas as
/// atividades ativas do projeto, sem corte por squad nem por quem cadastrou. So o card
/// "Concluidas · voce" (<c>UserCompleted</c>) segue do usuario logado.</summary>
public class GetTeamDashboardQueryHandlerTests
{
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private GetTeamDashboardQueryHandler NewHandler()
    => new(_activities, _users, _workflows, _currentUser);

  /// <summary>Perfil nao-admin com squad: o escopo de equipe existe, mas o Painel nao o usa.
  /// O projeto ativo e acessivel.</summary>
  private void StubNonAdminWithSquad(Guid projectId)
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectId }));
    _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(new[] { Guid.NewGuid() }));
  }

  private static ActivityAggregate Activity(Guid projectId, Guid? squadId, Guid createdBy, EExecutionStatus status)
  {
    var activity = ActivityAggregate.Create(
      "DRH-1", "Titulo", "d", "S1", WorkflowId.CreateNew(), projectId, null, createdBy, 3m);
    if (squadId is Guid s) activity.AssignOwnership(Guid.NewGuid(), s, Guid.NewGuid());
    var now = DateTime.UtcNow;
    var completedAt = status == EExecutionStatus.Completed ? now.AddMinutes(-5) : (DateTime?)null;
    activity.RegisterExecution(Guid.NewGuid(), status, now.AddHours(-1), completedAt, createdBy);
    return activity;
  }

  [Fact]
  public async Task Handle_NonAdminWithSquad_CountsEveryActivityOfTheProject()
  {
    var projectId = Guid.NewGuid();
    var me = Guid.NewGuid();
    var colleague = Guid.NewGuid();
    StubNonAdminWithSquad(projectId);
    _activities.GetActiveByProjectAsync(projectId, Arg.Any<CancellationToken>())
      .Returns(new List<ActivityAggregate>
      {
        Activity(projectId, Guid.NewGuid(), colleague, EExecutionStatus.Running),
        Activity(projectId, Guid.NewGuid(), colleague, EExecutionStatus.Running),
        Activity(projectId, null, colleague, EExecutionStatus.Running),
        Activity(projectId, Guid.NewGuid(), colleague, EExecutionStatus.AwaitingApproval),
        Activity(projectId, Guid.NewGuid(), colleague, EExecutionStatus.Completed),
        Activity(projectId, null, me, EExecutionStatus.Completed),
      });

    var dto = await NewHandler().Handle(
      new GetTeamDashboardQuery(me, projectId, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow), CancellationToken.None);

    Assert.Equal(3, dto.Kpis.TeamRunning);
    Assert.Equal(1, dto.Kpis.TeamTesting);
    Assert.Equal(2, dto.Kpis.TeamCompleted);
    Assert.Equal(6, dto.ByWorkflow.Sum(w => w.Count));
    Assert.Equal(
      new[] { colleague.ToString(), me.ToString() }.OrderBy(x => x),
      dto.CompletedByUser.Select(u => u.UserId).OrderBy(x => x));
    await _currentUser.DidNotReceive().GetSquadViewScopeAsync(Arg.Any<CancellationToken>());
  }

  /// <summary>"Concluidas · voce" continua so do usuario logado, mesmo com o resto do painel
  /// falando do projeto.</summary>
  [Fact]
  public async Task Handle_UserCompleted_CountsOnlyTheLoggedUser()
  {
    var projectId = Guid.NewGuid();
    var me = Guid.NewGuid();
    var colleague = Guid.NewGuid();
    StubNonAdminWithSquad(projectId);
    _activities.GetActiveByProjectAsync(projectId, Arg.Any<CancellationToken>())
      .Returns(new List<ActivityAggregate>
      {
        Activity(projectId, Guid.NewGuid(), me, EExecutionStatus.Completed),
        Activity(projectId, Guid.NewGuid(), colleague, EExecutionStatus.Completed),
        Activity(projectId, Guid.NewGuid(), colleague, EExecutionStatus.Completed),
      });

    var dto = await NewHandler().Handle(
      new GetTeamDashboardQuery(me, projectId, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow), CancellationToken.None);

    Assert.Equal(3, dto.Kpis.TeamCompleted);
    Assert.Equal(1, dto.Kpis.UserCompleted);
  }

  /// <summary>Projeto ativo fora dos acessiveis: painel vazio, sem consultar atividades.</summary>
  [Fact]
  public async Task Handle_ProjectNotAccessible_ReturnsEmptyWithoutQuerying()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.None);

    var dto = await NewHandler().Handle(
      new GetTeamDashboardQuery(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(0, dto.Kpis.TeamRunning);
    Assert.Equal(0, dto.Kpis.UserCompleted);
    Assert.Empty(dto.ByWorkflow);
    await _activities.DidNotReceive().GetActiveByProjectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Sem projeto ativo na sessao nao ha painel: vazio, sem consultar atividades.</summary>
  [Fact]
  public async Task Handle_WithoutActiveProject_ReturnsEmpty()
  {
    var dto = await NewHandler().Handle(
      new GetTeamDashboardQuery(Guid.NewGuid(), null), CancellationToken.None);

    Assert.Equal(0, dto.Kpis.TeamRunning);
    await _activities.DidNotReceive().GetActiveByProjectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }
}
