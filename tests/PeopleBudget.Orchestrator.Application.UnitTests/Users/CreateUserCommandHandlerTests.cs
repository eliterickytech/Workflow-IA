using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

/// <summary>
/// Cobre CreateUserCommandHandler: projeto derivado das equipes, recusa de equipes de projetos
/// diferentes, inexistentes ou inativas, vinculo novo para e-mail de outro projeto e, com equipes so
/// globais, a resolucao pela sessao (sessao, primeiro ativo, primeiro).
/// </summary>
public class CreateUserCommandHandlerTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
  private readonly ISquadRepository _squadRepository = Substitute.For<ISquadRepository>();
  private readonly IProjectRepository _projectRepository = Substitute.For<IProjectRepository>();

  /// <summary>Equipe global do catalogo: nao decide o projeto.</summary>
  private readonly SquadAggregate _global = SquadAggregate.Create("Global", "global", null, Guid.NewGuid());

  private UserAggregate? _added;

  public CreateUserCommandHandlerTests()
  {
    _repository.When(r => r.AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>()))
      .Do(ci => _added = ci.Arg<UserAggregate>());
  }

  private CreateUserCommandHandler NewHandler()
    => new(_repository, _roleRepository, _squadRepository, _projectRepository);

  private void StubCatalogs(IEnumerable<RoleAggregate>? roles = null, IEnumerable<SquadAggregate>? squads = null)
  {
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)(roles?.ToList() ?? new List<RoleAggregate>()));
    _squadRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SquadAggregate>)(squads ?? []).Append(_global).ToList());
  }

  private void StubProjects(params ProjectAggregate[] projects)
  {
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)projects.ToList());
    foreach (var p in projects)
      _projectRepository.GetByIdAsync(p.Id, Arg.Any<CancellationToken>()).Returns(p);
  }

  private static ProjectAggregate ActiveProject(string name = "Ativo")
    => ProjectAggregate.Create(name, name.ToLowerInvariant(), "desc", Guid.NewGuid());

  private static ProjectAggregate InactiveProject()
  {
    var p = ProjectAggregate.Create("Inativo", "inativo", "desc", Guid.NewGuid());
    p.Deactivate();
    return p;
  }

  /// <summary>Request so com a equipe global: o projeto sai da sessao, como antes.</summary>
  private CreateUserRequest Req(string email = "a@x.com", string name = "A")
    => new(email, name, null, new[] { _global.Id.Value.ToString() });

  private static CreateUserRequest ReqWith(string email, params SquadAggregate[] squads)
    => new(email, email, null, squads.Select(s => s.Id.Value.ToString()).ToList());

  /// <summary>O projeto do vinculo e o da equipe, nao o projeto ativo da sessao de quem cadastra.</summary>
  [Fact]
  public async Task Handle_DerivesProjectFromSquad_IgnoringSessionProject()
  {
    var session = ActiveProject("PeopleBudget");
    var taf = ActiveProject("TAF");
    var squad = SquadAggregate.Create("TAF", "taf", null, Guid.NewGuid(), taf.Id);
    StubProjects(session, taf);
    StubCatalogs(squads: new[] { squad });

    var dto = await NewHandler().Handle(
      new CreateUserCommand(ReqWith("souza@x.com", squad, _global), session.Id.Value.ToString()),
      CancellationToken.None);

    Assert.Equal(taf.Id, _added!.Projects.Single().ProjectId);
    Assert.Equal(taf.Id.Value.ToString(), dto.ProjectId);
    Assert.True(dto.IsPendingRelease);
    Assert.Equal(2, dto.Squads.Count);
  }

  [Fact]
  public async Task Handle_SquadsOfDifferentProjects_Throws()
  {
    var a = SquadAggregate.Create("A", "a", null, Guid.NewGuid(), ProjectId.CreateNew());
    var b = SquadAggregate.Create("B", "b", null, Guid.NewGuid(), ProjectId.CreateNew());
    StubCatalogs(squads: new[] { a, b });

    var ex = await Assert.ThrowsAsync<DomainException>(() =>
      NewHandler().Handle(new CreateUserCommand(ReqWith("a@x.com", a, b)), CancellationToken.None));

    Assert.Equal("As equipes selecionadas pertencem a projetos diferentes.", ex.Message);
    await _repository.DidNotReceive().AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_UnknownOrInactiveSquad_Throws()
  {
    var inactive = SquadAggregate.Create("Velha", "velha", null, Guid.NewGuid(), ProjectId.CreateNew());
    inactive.Deactivate(Guid.NewGuid());
    StubCatalogs(squads: new[] { inactive });
    var handler = NewHandler();

    var unknown = await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
      new CreateUserCommand(new CreateUserRequest("a@x.com", "A", null, new[] { Guid.NewGuid().ToString() })),
      CancellationToken.None));
    var off = await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new CreateUserCommand(ReqWith("a@x.com", inactive)), CancellationToken.None));

    Assert.Contains("nao existe", unknown.Message);
    Assert.Contains("inativa", off.Message);
    await _repository.DidNotReceive().AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>E-mail ja cadastrado em OUTRO projeto: a mesma pessoa ganha o vinculo no projeto da
  /// equipe (multi-projeto), com a senha que ja tem; o vinculo antigo fica intacto.</summary>
  [Fact]
  public async Task Handle_EmailInOtherProject_AddsMembershipToSamePerson()
  {
    var other = ProjectId.CreateNew();
    var taf = ActiveProject("TAF");
    var squad = SquadAggregate.Create("TAF", "taf", null, Guid.NewGuid(), taf.Id);
    var existing = UserAggregate.CreateWithMembership(
      UserProjectMembership.Create(other, "multi@x.com", "hash", null, "Multi"));
    _repository.GetByEmailAsync("multi@x.com", Arg.Any<CancellationToken>()).Returns(existing);
    StubProjects(taf);
    StubCatalogs(squads: new[] { squad });

    var dto = await NewHandler().Handle(new CreateUserCommand(ReqWith("multi@x.com", squad)), CancellationToken.None);

    Assert.Equal(2, existing.Projects.Count);
    Assert.NotNull(existing.MembershipByProject(other));
    var added = existing.MembershipByProject(taf.Id)!;
    Assert.Equal("hash", added.PasswordHash);
    Assert.True(added.IsPendingRelease);
    Assert.Equal(existing.Id.Value.ToString(), dto.Id);
    await _repository.Received(1).UpdateAsync(existing, Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DuplicateEmailInSquadProject_Throws()
  {
    var taf = ActiveProject("TAF");
    var squad = SquadAggregate.Create("TAF", "taf", null, Guid.NewGuid(), taf.Id);
    var existing = UserAggregate.CreateWithMembership(
      UserProjectMembership.Create(taf.Id, "dup@x.com", "hash", null, "Dup"));
    _repository.GetByEmailAsync("dup@x.com", Arg.Any<CancellationToken>()).Returns(existing);
    StubProjects(taf);
    StubCatalogs(squads: new[] { squad });

    await Assert.ThrowsAsync<DuplicateEmailException>(() =>
      NewHandler().Handle(new CreateUserCommand(ReqWith("dup@x.com", squad)), CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_GlobalSquadsOnly_NoProjectId_UsesFirstActiveProject()
  {
    var active = ActiveProject();
    StubProjects(active);
    StubCatalogs();

    var dto = await NewHandler().Handle(
      new CreateUserCommand(Req("New@X.com", "Novo Usuario")), CancellationToken.None);

    Assert.Equal("new@x.com", dto.Email);
    Assert.True(dto.IsActive);
    Assert.Equal(active.Id, _added!.Projects.First().ProjectId);
  }

  [Fact]
  public async Task Handle_GlobalSquadsOnly_PrefersSessionProject()
  {
    var token = ActiveProject("Token");
    var otherActive = ActiveProject("Outro");
    StubProjects(otherActive, token);
    StubCatalogs();

    await NewHandler().Handle(new CreateUserCommand(Req(), token.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(token.Id, _added!.Projects.First().ProjectId);
  }

  [Fact]
  public async Task Handle_GlobalSquadsOnly_SessionProjectNotFound_FallsBackToActive()
  {
    var active = ActiveProject();
    StubProjects(active);
    StubCatalogs();

    await NewHandler().Handle(new CreateUserCommand(Req(), Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.Equal(active.Id, _added!.Projects.First().ProjectId);
  }

  [Fact]
  public async Task Handle_GlobalSquadsOnly_InvalidProjectIdString_FallsBackToActive()
  {
    var active = ActiveProject();
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { active });
    StubCatalogs();

    await NewHandler().Handle(new CreateUserCommand(Req(), "nao-e-guid"), CancellationToken.None);

    await _projectRepository.DidNotReceive().GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>());
    Assert.Equal(active.Id, _added!.Projects.First().ProjectId);
  }

  [Fact]
  public async Task Handle_GlobalSquadsOnly_NoActiveProject_UsesFirstAsFallback()
  {
    var inactive = InactiveProject();
    StubProjects(inactive);
    StubCatalogs();

    await NewHandler().Handle(new CreateUserCommand(Req()), CancellationToken.None);

    Assert.Equal(inactive.Id, _added!.Projects.First().ProjectId);
  }

  /// <summary>RIC-183 (regra dura): criar usuario sem squad e rejeitado.</summary>
  [Fact]
  public async Task Handle_WithoutSquad_ThrowsDomainException()
  {
    StubProjects(ActiveProject());
    StubCatalogs();

    await Assert.ThrowsAsync<DomainException>(() =>
      NewHandler().Handle(new CreateUserCommand(new CreateUserRequest("a@x.com", "A")), CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_NoProjects_ThrowsDomainException()
  {
    StubProjects();
    StubCatalogs();

    var ex = await Assert.ThrowsAsync<DomainException>(() =>
      NewHandler().Handle(new CreateUserCommand(Req()), CancellationToken.None));
    Assert.Contains("Nenhum projeto", ex.Message);
  }

  [Fact]
  public async Task Handle_WithRolesAndSquads_ResolvesNamesInDto()
  {
    var active = ActiveProject();
    var role = RoleAggregate.Create("Desenvolvedor", null, "#fff", "icon", Guid.NewGuid());
    var squad = SquadAggregate.Create("Squad A", "squad-a", null, Guid.NewGuid(), active.Id);
    StubProjects(active);
    StubCatalogs(new[] { role }, new[] { squad });

    var dto = await NewHandler().Handle(
      new CreateUserCommand(new CreateUserRequest(
        "a@x.com", "A",
        new[] { role.Id.Value.ToString() },
        new[] { squad.Id.Value.ToString() })),
      CancellationToken.None);

    Assert.Single(dto.Roles);
    Assert.Equal("Desenvolvedor", dto.Roles[0].Name);
    Assert.Single(dto.Squads);
    Assert.Equal("Squad A", dto.Squads[0].Name);
  }
}
