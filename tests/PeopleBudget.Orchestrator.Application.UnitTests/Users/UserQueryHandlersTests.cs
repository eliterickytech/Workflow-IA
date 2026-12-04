using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

/// <summary>Cobre ListUsersQueryHandler (escopo por projeto derivado no servidor,
/// RIC-183), GetUserByIdQueryHandler e GetMyProjectsQueryHandler.</summary>
public class UserQueryHandlersTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
  private readonly ISquadRepository _squadRepository = Substitute.For<ISquadRepository>();
  private readonly IProjectRepository _projectRepository = Substitute.For<IProjectRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  /// <summary>Default: escopo global (ve tudo), o equivalente ao comportamento
  /// pre-RIC-183. Testes de escopo estreitam via <see cref="StubScope"/>.</summary>
  public UserQueryHandlersTests()
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);

  private void StubScope(params Guid[] projectIds)
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(projectIds));

  private ListUsersQueryHandler NewListHandler()
    => new(_repository, _roleRepository, _squadRepository, _currentUser);

  private void StubCatalogs(IEnumerable<RoleAggregate>? roles = null, IEnumerable<SquadAggregate>? squads = null)
  {
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)(roles?.ToList() ?? new List<RoleAggregate>()));
    _squadRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SquadAggregate>)(squads?.ToList() ?? new List<SquadAggregate>()));
  }

  private void StubList(IEnumerable<UserAggregate> items, int total)
    => _repository.ListAsync(
        Arg.Any<ProjectId?>(), Arg.Any<RoleId?>(), Arg.Any<bool?>(), Arg.Any<string?>(),
        Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<UserAggregate>)items.ToList(), total));

  private static UserProjectMembership Membership(ProjectId projectId, string email, IEnumerable<RoleId>? roles = null)
    => UserProjectMembership.Create(projectId, email, "hash", null, "Usuario", roles);

  // ── ListUsers ──────────────────────────────────────────────────────────────

  [Fact]
  public async Task List_GlobalScope_MapsFirstMembership()
  {
    var user = UserAggregate.CreateWithMembership(Membership(ProjectId.CreateNew(), "only@x.com"));
    StubList(new[] { user }, 1);
    StubCatalogs();

    var result = await NewListHandler().Handle(new ListUsersQuery(), CancellationToken.None);

    Assert.Single(result.Items);
    Assert.Equal("only@x.com", result.Items[0].Email);
    Assert.Equal(1, result.Total);
  }

  /// <summary>RIC-183: o escopo derivado no servidor vai ao repositorio como
  /// allowedProjectIds e o DTO usa o vinculo DENTRO do escopo (nao o primeiro).</summary>
  [Fact]
  public async Task List_WithScopedProject_UsesInScopeMembershipAndPassesAllowedIds()
  {
    var pId = ProjectId.CreateNew();
    var role = RoleAggregate.Create("Desenvolvedor", null, null, null, Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(ProjectId.CreateNew(), "first@x.com"));
    user.AddMembership(Membership(pId, "project@x.com"));
    StubList(new[] { user }, 1);
    StubCatalogs(new[] { role });
    StubScope(pId.Value);

    var result = await NewListHandler().Handle(
      new ListUsersQuery(ProjectId: pId.Value.ToString(), RoleId: role.Id.Value.ToString()),
      CancellationToken.None);

    Assert.Equal("project@x.com", result.Items[0].Email);
    await _repository.Received(1).ListAsync(
      Arg.Is<ProjectId?>(p => p == null),
      Arg.Is<RoleId?>(r => r != null && r.Value == role.Id.Value),
      Arg.Any<bool?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(a => a != null && a.Count == 1 && a.Contains(pId.Value)),
      Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-183: vinculo fora do escopo NAO vaza mais como fallback — o
  /// usuario sem membership no escopo sai da lista.</summary>
  [Fact]
  public async Task List_MembershipOutsideScope_IsFilteredOut()
  {
    var user = UserAggregate.CreateWithMembership(Membership(ProjectId.CreateNew(), "first@x.com"));
    StubList(new[] { user }, 1);
    StubCatalogs();
    StubScope(Guid.NewGuid());

    var result = await NewListHandler().Handle(
      new ListUsersQuery(ProjectId: Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.Empty(result.Items);
  }

  [Fact]
  public async Task List_UserWithoutMembership_IsFilteredOut()
  {
    StubList(new[] { UserAggregate.Create() }, 1);
    StubCatalogs();

    var result = await NewListHandler().Handle(new ListUsersQuery(), CancellationToken.None);

    Assert.Empty(result.Items);
    Assert.Equal(1, result.Total);
  }

  [Fact]
  public async Task List_InvalidFilterStrings_ParseToNull()
  {
    StubList(Array.Empty<UserAggregate>(), 0);
    StubCatalogs();

    await NewListHandler().Handle(new ListUsersQuery(ProjectId: "bad", RoleId: "bad"), CancellationToken.None);

    await _repository.Received(1).ListAsync(
      Arg.Is<ProjectId?>(p => p == null), Arg.Is<RoleId?>(r => r == null),
      Arg.Any<bool?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(a => a == null),
      Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-183: squad de OUTRO projeto nao resolve nome no chip — o mapa e
  /// escopado junto com a lista (sem vazamento de catalogo entre projetos).</summary>
  [Fact]
  public async Task List_SquadChipFromAnotherProject_IsNotResolved()
  {
    var pId = ProjectId.CreateNew();
    var foreignSquad = SquadAggregate.Create(
      "Equipe Alheia", "alheia", null, Guid.NewGuid(), ProjectId.CreateNew());
    var membership = Membership(pId, "u@x.com");
    membership.SetSquads(new[] { foreignSquad.Id });
    StubList(new[] { UserAggregate.CreateWithMembership(membership) }, 1);
    StubCatalogs(squads: new[] { foreignSquad });
    StubScope(pId.Value);

    var result = await NewListHandler().Handle(
      new ListUsersQuery(ProjectId: pId.Value.ToString()), CancellationToken.None);

    var squadRef = Assert.Single(result.Items[0].Squads);
    Assert.Equal(foreignSquad.Id.Value.ToString(), squadRef.Name);
  }

  // ── GetUserById ────────────────────────────────────────────────────────────

  [Fact]
  public async Task GetById_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = new GetUserByIdQueryHandler(_repository, _roleRepository, _squadRepository);
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new GetUserByIdQuery("nao-e-guid"), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = new GetUserByIdQueryHandler(_repository, _roleRepository, _squadRepository);

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new GetUserByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = new GetUserByIdQueryHandler(_repository, _roleRepository, _squadRepository);

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new GetUserByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_HappyPath_ReturnsDtoWithResolvedRole()
  {
    var role = RoleAggregate.Create("Gestor", null, null, null, Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(ProjectId.CreateNew(), "u@x.com", new[] { role.Id }));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs(new[] { role });
    var handler = new GetUserByIdQueryHandler(_repository, _roleRepository, _squadRepository);

    var dto = await handler.Handle(new GetUserByIdQuery(user.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal("u@x.com", dto.Email);
    Assert.Single(dto.Roles);
    Assert.Equal("Gestor", dto.Roles[0].Name);
  }

  // ── GetMyProjects ──────────────────────────────────────────────────────────

  [Fact]
  public async Task MyProjects_UserNull_ReturnsEmpty()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = new GetMyProjectsQueryHandler(_repository, _projectRepository, _roleRepository);

    var result = await handler.Handle(new GetMyProjectsQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(result);
  }

  [Fact]
  public async Task MyProjects_UserWithoutProjects_ReturnsEmpty()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = new GetMyProjectsQueryHandler(_repository, _projectRepository, _roleRepository);

    var result = await handler.Handle(new GetMyProjectsQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(result);
  }

  [Fact]
  public async Task MyProjects_ActiveMembership_ResolvesProjectAndRole()
  {
    var project = ProjectAggregate.Create("Projeto", "projeto", "desc", Guid.NewGuid());
    var role = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(project.Id, "u@x.com", new[] { role.Id }));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { project });
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)new List<RoleAggregate> { role });
    var handler = new GetMyProjectsQueryHandler(_repository, _projectRepository, _roleRepository);

    var result = await handler.Handle(new GetMyProjectsQuery(user.Id.Value), CancellationToken.None);

    Assert.Single(result);
    Assert.Equal("Projeto", result[0].ProjectName);
    Assert.Equal("projeto", result[0].ProjectSlug);
    Assert.Equal("Administrador", result[0].Role);
  }

  [Fact]
  public async Task MyProjects_ProjectMissingFromCatalog_IsSkipped()
  {
    var user = UserAggregate.CreateWithMembership(Membership(ProjectId.CreateNew(), "u@x.com"));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)new List<RoleAggregate>());
    var handler = new GetMyProjectsQueryHandler(_repository, _projectRepository, _roleRepository);

    var result = await handler.Handle(new GetMyProjectsQuery(user.Id.Value), CancellationToken.None);

    Assert.Empty(result);
  }

  [Fact]
  public async Task MyProjects_UnresolvableRole_DefaultsToMembro()
  {
    var project = ProjectAggregate.Create("Projeto", "projeto", "desc", Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(project.Id, "u@x.com"));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { project });
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)new List<RoleAggregate>());
    var handler = new GetMyProjectsQueryHandler(_repository, _projectRepository, _roleRepository);

    var result = await handler.Handle(new GetMyProjectsQuery(user.Id.Value), CancellationToken.None);

    Assert.Single(result);
    Assert.Equal("Membro", result[0].Role);
  }

  [Fact]
  public async Task MyProjects_InactiveMembership_IsExcluded()
  {
    var active = ProjectAggregate.Create("Ativo", "ativo", "desc", Guid.NewGuid());
    var inactiveProj = ProjectAggregate.Create("Outro", "outro", "desc", Guid.NewGuid());
    var activeMembership = Membership(active.Id, "active@x.com");
    var inactiveMembership = Membership(inactiveProj.Id, "inactive@x.com");
    inactiveMembership.Deactivate();
    var user = UserAggregate.CreateWithMembership(activeMembership);
    user.AddMembership(inactiveMembership);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { active, inactiveProj });
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)new List<RoleAggregate>());
    var handler = new GetMyProjectsQueryHandler(_repository, _projectRepository, _roleRepository);

    var result = await handler.Handle(new GetMyProjectsQuery(user.Id.Value), CancellationToken.None);

    Assert.Single(result);
    Assert.Equal("Ativo", result[0].ProjectName);
  }
}
