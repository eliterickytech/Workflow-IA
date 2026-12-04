using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

/// <summary>
/// RIC-219 + RIC-235. O que precisa ficar provado: o workspace materializado aponta para o
/// repositorio CENTRALIZADOR de IA quando ele existe, e nao para o subprojeto padrao do
/// catalogo — que pode ser um subdiretorio de codigo sem <c>.ai/</c> e faria o
/// <c>sync-workspace</c> recusar o caminho e manter um workspace velho em silencio.
/// </summary>
public class GetMyWorkspaceQueryHandlerTests
{
  private const string HubPath = "C:/Projetos/hr-workflow-ai";
  private const string BackendPath = "C:/Projetos/hr-workflow-ai/src/backend";

  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();

  private GetMyWorkspaceQueryHandler NewHandler() => new(_currentUser, _users, _projects);

  private static ProjectAggregate ProjectWithSubProjects(params string[] names)
  {
    var project = ProjectAggregate.Create("WorkflowAI", "workflowai", "desc", Guid.NewGuid());
    foreach (var name in names)
      project.AddSubProject(name, null, "desc", null, null, Guid.NewGuid());
    return project;
  }

  private void Arrange(ProjectAggregate project, UserAggregate user)
  {
    _currentUser.UserId.Returns(user.Id.Value);
    _currentUser.ActiveProjectId.Returns(project.Id.Value);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
  }

  private static UserAggregate UserWithPaths(
    ProjectAggregate project, params SubProjectPath[] paths)
  {
    var membership = UserProjectMembership.Create(project.Id, "dev@x.com", null, null, "Dev");
    membership.SetSubProjectPaths(paths);
    return UserAggregate.CreateWithMembership(membership);
  }

  [Fact]
  public async Task Handle_PrefersAiHub_OverCatalogDefaultSubProject()
  {
    var project = ProjectWithSubProjects("backend", "Workflow");
    var backend = project.SubProjects.First(s => s.Name == "backend");
    var workflow = project.SubProjects.First(s => s.Name == "Workflow");
    project.SetDefaultSubProject(backend.Id);

    var user = UserWithPaths(
      project,
      SubProjectPath.Create(backend.Id, BackendPath),
      SubProjectPath.Create(workflow.Id, HubPath, isDefaultForAI: true));
    Arrange(project, user);

    var dto = await NewHandler().Handle(new GetMyWorkspaceQuery(), CancellationToken.None);

    Assert.Equal(HubPath, dto.Path);
    Assert.Equal("Workflow", dto.SubProjectName);
    Assert.Equal(workflow.Id.Value.ToString(), dto.SubProjectId);
  }

  [Fact]
  public async Task Handle_FallsBackToCatalogDefault_WhenNoAiHubIsMarked()
  {
    var project = ProjectWithSubProjects("backend", "Workflow");
    var backend = project.SubProjects.First(s => s.Name == "backend");
    project.SetDefaultSubProject(backend.Id);

    var user = UserWithPaths(project, SubProjectPath.Create(backend.Id, BackendPath));
    Arrange(project, user);

    var dto = await NewHandler().Handle(new GetMyWorkspaceQuery(), CancellationToken.None);

    Assert.Equal(BackendPath, dto.Path);
    Assert.Equal("backend", dto.SubProjectName);
  }

  [Fact]
  public async Task Handle_IgnoresAiHub_WhenItsPathWasDeactivated()
  {
    var project = ProjectWithSubProjects("backend", "Workflow");
    var backend = project.SubProjects.First(s => s.Name == "backend");
    var workflow = project.SubProjects.First(s => s.Name == "Workflow");
    project.SetDefaultSubProject(backend.Id);

    var user = UserWithPaths(
      project,
      SubProjectPath.Create(backend.Id, BackendPath),
      SubProjectPath.Create(workflow.Id, HubPath, isActive: false, isDefaultForAI: true));
    Arrange(project, user);

    var dto = await NewHandler().Handle(new GetMyWorkspaceQuery(), CancellationToken.None);

    Assert.Equal("backend", dto.SubProjectName);
    Assert.Equal(BackendPath, dto.Path);
  }

  [Fact]
  public async Task Handle_KeepsHubPath_WhenSubProjectVanishedFromCatalog()
  {
    var project = ProjectWithSubProjects("backend");
    var backend = project.SubProjects.First();
    project.SetDefaultSubProject(backend.Id);

    var user = UserWithPaths(
      project, SubProjectPath.Create(SubProjectId.CreateNew(), HubPath, isDefaultForAI: true));
    Arrange(project, user);

    var dto = await NewHandler().Handle(new GetMyWorkspaceQuery(), CancellationToken.None);

    Assert.Equal(HubPath, dto.Path);
    Assert.Equal(string.Empty, dto.SubProjectId);
  }

  [Fact]
  public async Task Handle_ReturnsNullPath_WhenDefaultSubProjectHasNoRegisteredPath()
  {
    var project = ProjectWithSubProjects("backend");
    var user = UserWithPaths(project);
    Arrange(project, user);

    var dto = await NewHandler().Handle(new GetMyWorkspaceQuery(), CancellationToken.None);

    Assert.Null(dto.Path);
    Assert.Equal("backend", dto.SubProjectName);
  }

  [Fact]
  public async Task Handle_Throws_WhenProjectHasNoActiveSubProjectAndNoHub()
  {
    var project = ProjectWithSubProjects();
    var user = UserWithPaths(project);
    Arrange(project, user);

    await Assert.ThrowsAsync<DomainException>(
      () => NewHandler().Handle(new GetMyWorkspaceQuery(), CancellationToken.None));
  }
}
