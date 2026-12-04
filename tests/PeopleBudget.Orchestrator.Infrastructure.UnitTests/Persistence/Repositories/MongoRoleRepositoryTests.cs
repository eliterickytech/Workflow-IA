using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoRoleRepository. Colecao "roles".
[Collection("mongo")]
public class MongoRoleRepositoryTests
{
  private readonly MongoRoleRepository _repository;

  public MongoRoleRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<RoleAggregate>("roles");
    _repository = new MongoRoleRepository(fixture.Database);
  }

  private static RoleAggregate NewRole(string name = "Administrador")
    => RoleAggregate.Create(name, "descricao", "#fff", "icon", Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var role = NewRole();

    await _repository.AddAsync(role);
    var found = await _repository.GetByIdAsync(role.Id);

    Assert.NotNull(found);
    Assert.Equal(role.Id, found!.Id);
    Assert.Equal("Administrador", found.Name);
    Assert.True(found.IsActive);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(RoleId.CreateNew()));
  }

  [Fact]
  public async Task GetByNameAsync_ReturnsMatch()
  {
    await _repository.AddAsync(NewRole("Desenvolvedor"));
    await _repository.AddAsync(NewRole("Administrador"));

    var found = await _repository.GetByNameAsync("Desenvolvedor");

    Assert.NotNull(found);
    Assert.Equal("Desenvolvedor", found!.Name);
  }

  /// <summary>RIC-187: lookup por Code (identidade estavel do RBAC) — renomear o
  /// Name nao muda o resultado.</summary>
  [Fact]
  public async Task GetByCodeAsync_ReturnsMatchEvenAfterRename()
  {
    var role = NewRole("Administrador");
    await _repository.AddAsync(role);
    role.Update("Super Admin Renomeado", null, null, null, Guid.NewGuid());
    await _repository.UpdateAsync(role);

    var found = await _repository.GetByCodeAsync("administrador");

    Assert.NotNull(found);
    Assert.Equal(role.Id, found!.Id);
    Assert.Equal("Super Admin Renomeado", found.Name);
    Assert.Null(await _repository.GetByCodeAsync("codigo-inexistente"));
  }

  [Fact]
  public async Task ListAsync_WithoutFilter_ReturnsAllSortedByName()
  {
    await _repository.AddAsync(NewRole("Zelador"));
    await _repository.AddAsync(NewRole("Administrador"));

    var result = await _repository.ListAsync();

    Assert.Equal(2, result.Count);
    Assert.Equal("Administrador", result[0].Name);
    Assert.Equal("Zelador", result[1].Name);
  }

  [Fact]
  public async Task ListAsync_FilterByActive_ReturnsOnlyMatching()
  {
    await _repository.AddAsync(NewRole("Ativo"));
    var inactive = NewRole("Inativo");
    inactive.Deactivate(Guid.NewGuid());
    await _repository.AddAsync(inactive);

    var actives = await _repository.ListAsync(isActive: true);
    var inactives = await _repository.ListAsync(isActive: false);

    Assert.Single(actives);
    Assert.Equal("Ativo", actives[0].Name);
    Assert.Single(inactives);
    Assert.Equal("Inativo", inactives[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var role = NewRole();
    await _repository.AddAsync(role);

    role.Update("Gestor", "nova desc", "#000", "novo-icon", Guid.NewGuid());
    await _repository.UpdateAsync(role);

    var found = await _repository.GetByIdAsync(role.Id);
    Assert.Equal("Gestor", found!.Name);
  }
}
