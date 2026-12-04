using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoUserRepository. Colecao "users". Identidade/perfil
// vivem em projects[] (multitenant); o _id aceita CSUUID/Standard/string.
[Collection("mongo")]
public class MongoUserRepositoryTests
{
  private readonly MongoUserRepository _repository;

  public MongoUserRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<User>("users");
    _repository = new MongoUserRepository(fixture.Database);
  }

  private static User NewUser(
    ProjectId projectId,
    string email = "user@test.com",
    string displayName = "User Teste",
    string? googleId = null,
    RoleId? roleId = null,
    bool isActive = true)
  {
    var roles = roleId is null ? null : new[] { roleId };
    var membership = UserProjectMembership.Create(projectId, email, "hash", googleId, displayName, roles);
    if (!isActive) membership.Deactivate();
    return User.CreateWithMembership(membership);
  }

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var user = NewUser(ProjectId.CreateNew());

    await _repository.AddAsync(user);
    var found = await _repository.GetByIdAsync(user.Id);

    Assert.NotNull(found);
    Assert.Equal(user.Id, found!.Id);
    Assert.Equal("user@test.com", found.PrimaryEmail);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(UserId.CreateNew()));
  }

  [Fact]
  public async Task GetByEmailAsync_IsCaseInsensitive()
  {
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "person@test.com"));

    var found = await _repository.GetByEmailAsync("PERSON@TEST.COM");

    Assert.NotNull(found);
    Assert.Equal("person@test.com", found!.PrimaryEmail);
  }

  [Fact]
  public async Task GetByGoogleIdAsync_ReturnsMatch()
  {
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), googleId: "google-123"));

    var found = await _repository.GetByGoogleIdAsync("google-123");

    Assert.NotNull(found);
  }

  [Fact]
  public async Task GetByPasswordSetupTokenHashAsync_ReturnsMatch()
  {
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "setup@test.com", null, null, "Setup");
    membership.StartPasswordSetup("token-hash-xyz", DateTime.UtcNow.AddHours(1));
    var user = User.CreateWithMembership(membership);
    await _repository.AddAsync(user);

    var found = await _repository.GetByPasswordSetupTokenHashAsync("token-hash-xyz");

    Assert.NotNull(found);
    Assert.Equal(user.Id, found!.Id);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var projectId = ProjectId.CreateNew();
    var user = NewUser(projectId, displayName: "Antigo");
    await _repository.AddAsync(user);

    user.MembershipByProject(projectId)!.UpdateProfile("Novo Nome");
    await _repository.UpdateAsync(user);

    var found = await _repository.GetByIdAsync(user.Id);
    Assert.Equal("Novo Nome", found!.PrimaryDisplayName);
  }

  [Fact]
  public async Task DeleteAsync_RemovesUser()
  {
    var user = NewUser(ProjectId.CreateNew());
    await _repository.AddAsync(user);

    await _repository.DeleteAsync(user.Id);

    Assert.Null(await _repository.GetByIdAsync(user.Id));
  }

  [Fact]
  public async Task CountActiveByRoleIdAsync_CountsActiveMembershipsWithRole()
  {
    var roleId = RoleId.CreateNew();
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "a@test.com", roleId: roleId));
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "b@test.com", roleId: roleId));
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "c@test.com", roleId: RoleId.CreateNew()));

    var count = await _repository.CountActiveByRoleIdAsync(roleId);

    Assert.Equal(2, count);
  }

  [Fact]
  public async Task ListAsync_FiltersByProjectRoleActiveAndSearch()
  {
    var projectId = ProjectId.CreateNew();
    var roleId = RoleId.CreateNew();
    await _repository.AddAsync(NewUser(projectId, email: "alice@test.com", displayName: "Alice", roleId: roleId));
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "bob@test.com", displayName: "Bob"));

    var (byProject, projectTotal) = await _repository.ListAsync(projectId, null, null, null, 1, 20);
    Assert.Equal(1, projectTotal);
    Assert.Equal("alice@test.com", byProject[0].PrimaryEmail);

    var (byRole, roleTotal) = await _repository.ListAsync(null, roleId, null, null, 1, 20);
    Assert.Equal(1, roleTotal);

    var (byActive, activeTotal) = await _repository.ListAsync(null, null, true, null, 1, 20);
    Assert.Equal(2, activeTotal);
    Assert.Equal(2, byActive.Count);

    var (bySearch, searchTotal) = await _repository.ListAsync(null, null, null, "alice", 1, 20);
    Assert.Equal(1, searchTotal);
  }

  [Fact]
  public async Task ListAsync_ClampsPagination()
  {
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "a@test.com"));
    await _repository.AddAsync(NewUser(ProjectId.CreateNew(), email: "b@test.com"));

    var (items, total) = await _repository.ListAsync(null, null, null, null, page: 0, pageSize: 1);

    Assert.Equal(2, total);
    Assert.Single(items);
  }
}
