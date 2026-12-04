using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoSquadRepository. Colecao "squads".
[Collection("mongo")]
public class MongoSquadRepositoryTests
{
  private readonly MongoSquadRepository _repository;

  public MongoSquadRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<SquadAggregate>("squads");
    _repository = new MongoSquadRepository(fixture.Database);
  }

  private static SquadAggregate NewSquad(string name = "Backend", string slug = "backend")
    => SquadAggregate.Create(name, slug, "descricao", Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var squad = NewSquad();

    await _repository.AddAsync(squad);
    var found = await _repository.GetByIdAsync(squad.Id);

    Assert.NotNull(found);
    Assert.Equal(squad.Id, found!.Id);
    Assert.Equal("Backend", found.Name);
    Assert.Equal("backend", found.Slug);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(SquadId.CreateNew()));
  }

  [Fact]
  public async Task GetBySlugAsync_IsCaseInsensitive()
  {
    await _repository.AddAsync(NewSquad("Frontend", "frontend"));

    var found = await _repository.GetBySlugAsync("FRONTEND");

    Assert.NotNull(found);
    Assert.Equal("frontend", found!.Slug);
  }

  [Fact]
  public async Task ListAsync_WithoutFilter_ReturnsAllSortedByName()
  {
    await _repository.AddAsync(NewSquad("Zeta", "zeta"));
    await _repository.AddAsync(NewSquad("Alpha", "alpha"));

    var result = await _repository.ListAsync();

    Assert.Equal(2, result.Count);
    Assert.Equal("Alpha", result[0].Name);
  }

  [Fact]
  public async Task ListAsync_FilterByActive_ReturnsOnlyMatching()
  {
    await _repository.AddAsync(NewSquad("Ativo", "ativo"));
    var inactive = NewSquad("Inativo", "inativo");
    inactive.Deactivate(Guid.NewGuid());
    await _repository.AddAsync(inactive);

    var actives = await _repository.ListAsync(isActive: true);

    Assert.Single(actives);
    Assert.Equal("Ativo", actives[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var squad = NewSquad();
    await _repository.AddAsync(squad);

    squad.Update("Plataforma", "nova desc", Guid.NewGuid());
    await _repository.UpdateAsync(squad);

    var found = await _repository.GetByIdAsync(squad.Id);
    Assert.Equal("Plataforma", found!.Name);
  }
}
