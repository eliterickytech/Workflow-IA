using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Roles;
using PeopleBudget.Orchestrator.Application.Queries.Roles;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo pro aggregate: evita colisao entre o segmento de namespace
// "Roles" e o TIPO Role (CS0118/CS0234).
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Roles;

// Cobre RoleHandlers (List/Get/Create/Update/Delete): happy path (persistencia +
// DTO), ramos condicionais (activate/deactivate, nome nulo) e guardas not-found.
public class RoleHandlersTests
{
  private readonly IRoleRepository _repository = Substitute.For<IRoleRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public RoleHandlersTests()
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);

  private static RoleAggregate NewRole()
    => RoleAggregate.Create("Desenvolvedor", "Dev", "#fff", "code", Guid.NewGuid());

  private void StubFound(RoleAggregate role)
    => _repository.GetByIdAsync(Arg.Any<RoleId>(), Arg.Any<CancellationToken>()).Returns(role);

  private void StubMissing()
    => _repository.GetByIdAsync(Arg.Any<RoleId>(), Arg.Any<CancellationToken>()).Returns((RoleAggregate?)null);

  // ---- ListRolesQuery ----

  [Fact]
  public async Task List_ReturnsMappedRolesAndForwardsIsActiveFilter()
  {
    _repository.ListAsync(true, Arg.Any<CancellationToken>())
      .Returns(new List<RoleAggregate> { NewRole() });
    var handler = new RoleHandlers(_repository, _currentUser);

    var result = await handler.Handle(new ListRolesQuery(true), CancellationToken.None);

    var dto = Assert.Single(result);
    Assert.Equal("Desenvolvedor", dto.Name);
    await _repository.Received(1).ListAsync(true, Arg.Any<CancellationToken>());
  }

  // ---- GetRoleByIdQuery ----

  [Fact]
  public async Task Get_WhenFound_ReturnsDto()
  {
    var role = NewRole();
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);

    var dto = await handler.Handle(new GetRoleByIdQuery(role.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(role.Id.Value.ToString(), dto.Id);
    Assert.Equal("Desenvolvedor", dto.Name);
    Assert.True(dto.IsActive);
  }

  [Fact]
  public async Task Get_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new RoleHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetRoleByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- CreateRoleCommand ----

  [Fact]
  public async Task Create_WhenNameFree_PersistsAndReturnsDto()
  {
    _repository.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((RoleAggregate?)null);
    var handler = new RoleHandlers(_repository, _currentUser);
    var req = new CreateRoleRequest("Gestor", "Gestao", "#00f", "star");

    var dto = await handler.Handle(new CreateRoleCommand(req, Guid.NewGuid()), CancellationToken.None);

    await _repository.Received(1).AddAsync(Arg.Any<RoleAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("Gestor", dto.Name);
    Assert.Equal("Gestao", dto.Description);
    Assert.Equal("#00f", dto.Color);
    Assert.Equal("star", dto.Icon);
    Assert.True(dto.IsActive);
  }

  [Fact]
  public async Task Create_WhenNameExists_ThrowsAndDoesNotPersist()
  {
    _repository.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(NewRole());
    var handler = new RoleHandlers(_repository, _currentUser);
    var req = new CreateRoleRequest("Desenvolvedor");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new CreateRoleCommand(req, Guid.NewGuid()), CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<RoleAggregate>(), Arg.Any<CancellationToken>());
  }

  // ---- UpdateRoleCommand ----

  [Fact]
  public async Task Update_WhenIsActiveTrue_ActivatesAndUpdates()
  {
    var role = NewRole();
    role.Deactivate(Guid.NewGuid());
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);
    var req = new UpdateRoleRequest("NovoNome", "NovaDesc", "#111", "gear", IsActive: true);

    var dto = await handler.Handle(
      new UpdateRoleCommand(role.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("NovoNome", dto.Name);
    Assert.True(dto.IsActive);
    await _repository.Received(1).UpdateAsync(role, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenIsActiveFalse_Deactivates()
  {
    var role = NewRole();
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);
    var req = new UpdateRoleRequest("Nome", IsActive: false);

    var dto = await handler.Handle(
      new UpdateRoleCommand(role.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.False(dto.IsActive);
  }

  [Fact]
  public async Task Update_WhenNameNullAndIsActiveNull_KeepsCurrentNameWithoutToggling()
  {
    var role = NewRole();
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);
    // Ramo do ?? mantendo o nome atual e sem chamar Activate/Deactivate.
    var req = new UpdateRoleRequest();

    var dto = await handler.Handle(
      new UpdateRoleCommand(role.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Desenvolvedor", dto.Name);
    Assert.True(dto.IsActive);
    await _repository.Received(1).UpdateAsync(role, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new RoleHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(
        new UpdateRoleCommand(Guid.NewGuid().ToString(), new UpdateRoleRequest("X"), Guid.NewGuid()),
        CancellationToken.None));
  }

  // ---- DeleteRoleCommand ----

  [Fact]
  public async Task Delete_WhenFound_DeactivatesAndUpdates()
  {
    var role = NewRole();
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);

    await handler.Handle(
      new DeleteRoleCommand(role.Id.Value.ToString(), Guid.NewGuid()), CancellationToken.None);

    Assert.False(role.IsActive);
    await _repository.Received(1).UpdateAsync(role, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Delete_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new RoleHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DeleteRoleCommand(Guid.NewGuid().ToString(), Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task Create_WithProfile_AssociatesAndExposesInDto()
  {
    var handler = new RoleHandlers(_repository, _currentUser);

    var dto = await handler.Handle(new CreateRoleCommand(
      new CreateRoleRequest("Analista de Dados", Profile: "qa"), Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("qa", dto.Profile);
    await _repository.Received(1).AddAsync(
      Arg.Is<RoleAggregate>(r => r.Profile == ERbacProfile.Qa), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Create_WithUnknownProfile_ThrowsDomainException()
  {
    var handler = new RoleHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(() => handler.Handle(new CreateRoleCommand(
      new CreateRoleRequest("Analista", Profile: "super-user"), Guid.NewGuid()), CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<RoleAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Limpar o Profile de uma role do seed nao a rebaixa: o DTO expoe o
  /// perfil EFETIVO, e o fallback pelo Code estavel ("desenvolvedor") permanece.</summary>
  [Fact]
  public async Task Update_ClearingProfile_KeepsSeedCodeFallbackInDto()
  {
    var role = NewRole();
    role.SetProfile(ERbacProfile.Manager, Guid.NewGuid());
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);

    var dto = await handler.Handle(new UpdateRoleCommand(
      role.Id.Value.ToString(), new UpdateRoleRequest(Profile: null), Guid.NewGuid()), CancellationToken.None);

    Assert.Null(role.Profile);
    Assert.Equal("desenvolvedor", dto.Profile);
  }

  /// <summary>O caso que motivou a RIC-107: role customizada (code desconhecido)
  /// com perfil associado na tela Funcoes passa a resolver para esse perfil.</summary>
  [Fact]
  public async Task Update_CustomRole_WithProfile_ExposesAssociatedProfile()
  {
    var role = RoleAggregate.Create("Analista de Dados", null, null, null, Guid.NewGuid());
    StubFound(role);
    var handler = new RoleHandlers(_repository, _currentUser);

    var dto = await handler.Handle(new UpdateRoleCommand(
      role.Id.Value.ToString(), new UpdateRoleRequest(Profile: "gestor"), Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(ERbacProfile.Manager, role.Profile);
    Assert.Equal("gestor", dto.Profile);
  }
}
