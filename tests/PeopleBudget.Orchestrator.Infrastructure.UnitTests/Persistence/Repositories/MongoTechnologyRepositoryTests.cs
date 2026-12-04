using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using TechnologyAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Technology.Technology;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoTechnologyRepository. Colecao "technologies".
[Collection("mongo")]
public class MongoTechnologyRepositoryTests
{
  private readonly MongoTechnologyRepository _repository;

  public MongoTechnologyRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<TechnologyAggregate>("technologies");
    _repository = new MongoTechnologyRepository(fixture.Database);
  }

  private static TechnologyAggregate NewTechnology(string name = "C#")
    => TechnologyAggregate.Create(name, "descricao", "#512BD4", "dotnet", Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var tech = NewTechnology();

    await _repository.AddAsync(tech);
    var found = await _repository.GetByIdAsync(tech.Id);

    Assert.NotNull(found);
    Assert.Equal(tech.Id, found!.Id);
    Assert.Equal("C#", found.Name);
    Assert.True(found.IsActive);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(TechnologyId.CreateNew()));
  }

  [Fact]
  public async Task GetByNameAsync_ReturnsMatch()
  {
    await _repository.AddAsync(NewTechnology("Angular"));
    await _repository.AddAsync(NewTechnology("C#"));

    var found = await _repository.GetByNameAsync("Angular");

    Assert.NotNull(found);
    Assert.Equal("Angular", found!.Name);
  }

  [Fact]
  public async Task ListAsync_WithoutFilter_ReturnsAllSortedByName()
  {
    await _repository.AddAsync(NewTechnology("Zig"));
    await _repository.AddAsync(NewTechnology("Angular"));

    var result = await _repository.ListAsync();

    Assert.Equal(2, result.Count);
    Assert.Equal("Angular", result[0].Name);
  }

  [Fact]
  public async Task ListAsync_FilterByActive_ReturnsOnlyMatching()
  {
    await _repository.AddAsync(NewTechnology("Ativa"));
    var inactive = NewTechnology("Inativa");
    inactive.Deactivate(Guid.NewGuid());
    await _repository.AddAsync(inactive);

    var actives = await _repository.ListAsync(isActive: true);

    Assert.Single(actives);
    Assert.Equal("Ativa", actives[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var tech = NewTechnology();
    await _repository.AddAsync(tech);

    tech.Update("TypeScript", "nova desc", "#3178C6", "ts", Guid.NewGuid());
    await _repository.UpdateAsync(tech);

    var found = await _repository.GetByIdAsync(tech.Id);
    Assert.Equal("TypeScript", found!.Name);
  }
}
