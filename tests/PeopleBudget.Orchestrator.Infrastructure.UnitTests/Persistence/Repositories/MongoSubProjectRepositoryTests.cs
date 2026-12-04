using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoSubProjectRepository. Fachada de LEITURA sobre a
// colecao "projects": os subprojetos vivem embutidos em projects.subProjects[].
[Collection("mongo")]
public class MongoSubProjectRepositoryTests
{
  private readonly IMongoCollection<ProjectAggregate> _projects;
  private readonly MongoSubProjectRepository _repository;

  public MongoSubProjectRepositoryTests(MongoFixture fixture)
  {
    _projects = fixture.Reset<ProjectAggregate>("projects");
    _repository = new MongoSubProjectRepository(fixture.Database);
  }

  private static ProjectAggregate NewProject(string name, string slug)
    => ProjectAggregate.Create(name, slug, "descricao", Guid.NewGuid());

  [Fact]
  public async Task GetAllAsync_FlattensSubProjectsFromAllProjects()
  {
    var p1 = NewProject("P1", "p1");
    p1.AddSubProject("worker", null, "d", null, null, Guid.NewGuid());
    p1.AddSubProject("management", null, "d", null, null, Guid.NewGuid());
    var p2 = NewProject("P2", "p2");
    p2.AddSubProject("ui", null, "d", null, null, Guid.NewGuid());
    await _projects.InsertOneAsync(p1);
    await _projects.InsertOneAsync(p2);

    var result = await _repository.GetAllAsync();

    Assert.Equal(3, result.Count);
  }

  [Fact]
  public async Task GetByIdAsync_FindsSubProject()
  {
    var project = NewProject("P1", "p1");
    var sub = project.AddSubProject("worker", null, "d", null, null, Guid.NewGuid());
    await _projects.InsertOneAsync(project);

    var found = await _repository.GetByIdAsync(sub.Id);

    Assert.NotNull(found);
    Assert.Equal(sub.Id, found!.Id);
    Assert.Equal("worker", found.Name);
    Assert.Equal(project.Id, found.ProjectId);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(SubProjectId.CreateNew()));
  }

  [Fact]
  public async Task GetByNameAsync_IsCaseInsensitiveAndActiveOnly()
  {
    var project = NewProject("P1", "p1");
    project.AddSubProject("Worker", null, "d", null, null, Guid.NewGuid());
    await _projects.InsertOneAsync(project);

    var found = await _repository.GetByNameAsync("worker");

    Assert.NotNull(found);
    Assert.Equal("Worker", found!.Name);
  }

  [Fact]
  public async Task GetByNameAsync_WhenBlank_ReturnsNull()
  {
    Assert.Null(await _repository.GetByNameAsync("  "));
  }

  [Fact]
  public async Task GetByProjectIdAsync_ReturnsOnlyActiveSubsOfProject()
  {
    var project = NewProject("P1", "p1");
    project.AddSubProject("active-sub", null, "d", null, null, Guid.NewGuid());
    var inactive = project.AddSubProject("inactive-sub", null, "d", null, null, Guid.NewGuid());
    project.DeactivateSubProject(inactive.Id);
    await _projects.InsertOneAsync(project);
    // Outro projeto que nao deve aparecer.
    var other = NewProject("P2", "p2");
    other.AddSubProject("other-sub", null, "d", null, null, Guid.NewGuid());
    await _projects.InsertOneAsync(other);

    var result = await _repository.GetByProjectIdAsync(project.Id);

    Assert.Single(result);
    Assert.Equal("active-sub", result[0].Name);
    Assert.Equal(project.Id, result[0].ProjectId);
  }

  [Fact]
  public async Task GetByProjectIdAsync_WhenProjectMissing_ReturnsEmpty()
  {
    var result = await _repository.GetByProjectIdAsync(ProjectId.CreateNew());

    Assert.Empty(result);
  }
}
