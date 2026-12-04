using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Commands.Projects;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Projects;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo pro aggregate: evita colisao entre o segmento de namespace
// "Project" e o TIPO Project (CS0118). Nao importamos o namespace do aggregate.
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Projects;

// Cobre os handlers de Commands/Projects e Queries/Projects: happy path
// (persistencia + mapeamento para DTO) e guardas not-found (DomainException).
public class ProjectHandlersTests
{
  private readonly IProjectRepository _repository = Substitute.For<IProjectRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private static ProjectAggregate NewProject()
    => ProjectAggregate.Create("HR-PEOPLEBUDGET", "hr-peoplebudget", "Produto de orcamento", Guid.NewGuid());

  private void StubFound(ProjectAggregate project)
    => _repository.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

  private void StubMissing()
    => _repository.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);

  // ---- CreateProjectCommandHandler ----

  [Fact]
  public async Task Create_PersistsProjectAndReturnsDto()
  {
    var handler = new CreateProjectCommandHandler(_repository);
    var actor = Guid.NewGuid();
    var req = new CreateProjectRequest("Novo Projeto", "novo-projeto", "Descricao");

    var dto = await handler.Handle(new CreateProjectCommand(req, actor), CancellationToken.None);

    await _repository.Received(1).AddAsync(Arg.Any<ProjectAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("Novo Projeto", dto.Name);
    Assert.Equal("novo-projeto", dto.Slug);
    Assert.Equal("Descricao", dto.Description);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
  }

  // ---- UpdateProjectCommandHandler ----

  [Fact]
  public async Task Update_WhenFound_AppliesChangesAndUpdates()
  {
    var project = NewProject();
    StubFound(project);
    var handler = new UpdateProjectCommandHandler(_repository);
    var req = new UpdateProjectRequest("Nome Novo", "Desc Nova");

    var dto = await handler.Handle(
      new UpdateProjectCommand(project.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Nome Novo", dto.Name);
    Assert.Equal("Desc Nova", dto.Description);
    // Slug nao muda no Update.
    Assert.Equal("hr-peoplebudget", dto.Slug);
    await _repository.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new UpdateProjectCommandHandler(_repository);
    var req = new UpdateProjectRequest("N", "D");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new UpdateProjectCommand(Guid.NewGuid().ToString(), req, Guid.NewGuid()), CancellationToken.None));
  }

  // ---- DeactivateProjectCommandHandler ----

  [Fact]
  public async Task Deactivate_WhenFound_DeactivatesAndUpdates()
  {
    var project = NewProject();
    StubFound(project);
    var handler = new DeactivateProjectCommandHandler(_repository);

    var dto = await handler.Handle(new DeactivateProjectCommand(project.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repository.Received(1).UpdateAsync(project, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Deactivate_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new DeactivateProjectCommandHandler(_repository);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DeactivateProjectCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- GetProjectByIdQueryHandler ----

  [Fact]
  public async Task GetById_WhenFound_ReturnsDto()
  {
    var project = NewProject();
    StubFound(project);
    var handler = new GetProjectByIdQueryHandler(_repository);

    var dto = await handler.Handle(new GetProjectByIdQuery(project.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(project.Id.Value.ToString(), dto.Id);
    Assert.Equal("HR-PEOPLEBUDGET", dto.Name);
  }

  [Fact]
  public async Task GetById_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new GetProjectByIdQueryHandler(_repository);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetProjectByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- ListProjectsQueryHandler ----

  [Fact]
  public async Task List_AsGlobalAdmin_ReturnsAllMappedToDto()
  {
    _currentUser.IsGlobalAdmin.Returns(true);
    _repository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { NewProject(), NewProject() });
    var handler = new ListProjectsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListProjectsQuery(), CancellationToken.None);

    Assert.Equal(2, result.Count);
    await _repository.Received(1).GetAllAsync(Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WhenEmpty_ReturnsEmpty()
  {
    _currentUser.IsGlobalAdmin.Returns(true);
    _repository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    var handler = new ListProjectsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListProjectsQuery(), CancellationToken.None);

    Assert.Empty(result);
  }

  [Fact]
  public async Task List_AsNonAdmin_ReturnsOnlyAccessibleProjects()
  {
    var mine = NewProject();
    var foreign = NewProject();
    _currentUser.IsGlobalAdmin.Returns(false);
    _currentUser.GetAccessibleProjectIdsAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyCollection<Guid>)new[] { mine.Id.Value });
    _repository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { mine, foreign });
    var handler = new ListProjectsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListProjectsQuery(), CancellationToken.None);

    Assert.Single(result);
    Assert.Equal(mine.Id.Value.ToString(), result[0].Id);
  }
}
