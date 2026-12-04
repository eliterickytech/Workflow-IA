using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoProjectRepository. Colecao "projects".
[Collection("mongo")]
public class MongoProjectRepositoryTests
{
  private readonly MongoProjectRepository _repository;

  public MongoProjectRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<ProjectAggregate>("projects");
    _repository = new MongoProjectRepository(fixture.Database);
  }

  private static ProjectAggregate NewProject(string name = "HR-PEOPLEBUDGET", string slug = "hr-peoplebudget")
    => ProjectAggregate.Create(name, slug, "descricao", Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var project = NewProject();

    await _repository.AddAsync(project);
    var found = await _repository.GetByIdAsync(project.Id);

    Assert.NotNull(found);
    Assert.Equal(project.Id, found!.Id);
    Assert.Equal("HR-PEOPLEBUDGET", found.Name);
    Assert.Equal("hr-peoplebudget", found.Slug);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(ProjectId.CreateNew()));
  }

  [Fact]
  public async Task GetBySlugAsync_ReturnsActiveMatch()
  {
    await _repository.AddAsync(NewProject(slug: "alpha"));

    var found = await _repository.GetBySlugAsync("alpha");

    Assert.NotNull(found);
    Assert.Equal("alpha", found!.Slug);
  }

  [Fact]
  public async Task GetBySlugAsync_WhenInactive_ReturnsNull()
  {
    var project = NewProject(slug: "beta");
    project.Deactivate();
    await _repository.AddAsync(project);

    Assert.Null(await _repository.GetBySlugAsync("beta"));
  }

  [Fact]
  public async Task GetByNameAsync_IsCaseInsensitive()
  {
    await _repository.AddAsync(NewProject(name: "HR-PEOPLEBUDGET"));

    var found = await _repository.GetByNameAsync("hr-peoplebudget");

    Assert.NotNull(found);
    Assert.Equal("HR-PEOPLEBUDGET", found!.Name);
  }

  [Fact]
  public async Task GetByNameAsync_WhenBlankOrMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByNameAsync("   "));
    Assert.Null(await _repository.GetByNameAsync("inexistente"));
  }

  [Fact]
  public async Task GetBySubProjectIdAsync_FindsContainingProject()
  {
    var project = NewProject();
    var sub = project.AddSubProject("worker", null, "desc", null, null, Guid.NewGuid());
    await _repository.AddAsync(project);
    await _repository.AddAsync(NewProject(name: "OTHER", slug: "other"));

    var found = await _repository.GetBySubProjectIdAsync(sub.Id);

    Assert.NotNull(found);
    Assert.Equal(project.Id, found!.Id);
  }

  [Fact]
  public async Task GetAllAsync_ReturnsEveryProject()
  {
    await _repository.AddAsync(NewProject(name: "A", slug: "a"));
    await _repository.AddAsync(NewProject(name: "B", slug: "b"));

    var result = await _repository.GetAllAsync();

    Assert.Equal(2, result.Count);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var project = NewProject();
    await _repository.AddAsync(project);

    project.Update("Renamed", "nova desc", Guid.NewGuid());
    await _repository.UpdateAsync(project);

    var found = await _repository.GetByIdAsync(project.Id);
    Assert.Equal("Renamed", found!.Name);
  }
}
