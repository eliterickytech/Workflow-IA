using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using ProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

// Cobre UpdateUserCommandHandler: id invalido, usuario/vinculo ausente, liberacao
// (envia e-mail), porteiro IsActive, guarda de ultimo admin e falha de e-mail.
public class UpdateUserCommandHandlerTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
  private readonly ISquadRepository _squadRepository = Substitute.For<ISquadRepository>();
  private readonly IProjectRepository _projectRepository = Substitute.For<IProjectRepository>();
  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();
  private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();
  private readonly IAccountEmailService _accountEmail = Substitute.For<IAccountEmailService>();
  private readonly ILogger<UpdateUserCommandHandler> _logger = Substitute.For<ILogger<UpdateUserCommandHandler>>();

  private UpdateUserCommandHandler NewHandler()
    => new(_repository, _roleRepository, _squadRepository, _projectRepository, _providers, _auditLog, _accountEmail, _logger);

  private void StubCatalogs(IEnumerable<RoleAggregate>? roles = null, IEnumerable<SquadAggregate>? squads = null)
  {
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)(roles?.ToList() ?? new List<RoleAggregate>()));
    _squadRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SquadAggregate>)(squads?.ToList() ?? new List<SquadAggregate>()));
  }

  private static UserAggregate UserWith(UserProjectMembership m) => UserAggregate.CreateWithMembership(m);

  private static UserProjectMembership Membership(
    bool pending = false, IEnumerable<RoleId>? roles = null)
    => UserProjectMembership.Create(
      ProjectId.CreateNew(), "user@x.com", "hash", null, "Usuario", roles, null, isPendingRelease: pending);

  [Fact]
  public async Task Handle_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UpdateUserCommand("nao-e-guid", new UpdateUserRequest()), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UpdateUserCommand(Guid.NewGuid().ToString(), new UpdateUserRequest()), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UpdateUserCommand(Guid.NewGuid().ToString(), new UpdateUserRequest()), CancellationToken.None));
  }

  /// <summary>RIC-183 (regra dura): remover todas as squads do vinculo e rejeitado —
  /// toda pessoa deve pertencer a pelo menos uma squad.</summary>
  [Fact]
  public async Task Handle_EmptySquadIds_ThrowsDomainException()
  {
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(
        new UpdateUserCommand(
          user.Id.Value.ToString(),
          new UpdateUserRequest(SquadIds: Array.Empty<string>())),
        CancellationToken.None));
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_LlmProviderIds_GrantsTokenlessRefs_AndSetsDefault()
  {
    var provA = AiProviderId.CreateNew();
    var provB = AiProviderId.CreateNew();
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(ProviderAggregate.Create("Anthropic", null, false));
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(
        LlmProviderIds: new[] { provA.Value.ToString(), provB.Value.ToString() },
        DefaultLlmProviderId: provA.Value.ToString())),
      CancellationToken.None);

    Assert.Equal(2, dto.LlmProviderIds!.Count);
    Assert.Equal(provA.Value.ToString(), dto.DefaultLlmProviderId);
    Assert.Equal(provA, user.DefaultLlmProviderId);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_LlmGranted_WithoutValidDefault_Throws()
  {
    var provA = AiProviderId.CreateNew();
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    var handler = NewHandler();

    await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(
        LlmProviderIds: new[] { provA.Value.ToString() },
        DefaultLlmProviderId: null)),
      CancellationToken.None));
  }

  [Fact]
  public async Task Handle_LlmGranted_EmptyList_ClearsDefault()
  {
    var provA = AiProviderId.CreateNew();
    var user = UserWith(Membership());
    user.SetDefaultLlmProvider(provA);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(
        LlmProviderIds: Array.Empty<string>())),
      CancellationToken.None);

    Assert.Null(user.DefaultLlmProviderId);
    Assert.Empty(dto.LlmProviderIds!);
  }

  [Fact]
  public async Task Handle_UpdateDisplayNameOnly_PersistsAndAudits()
  {
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(DisplayName: "Novo Nome")),
      CancellationToken.None);

    Assert.Equal("Novo Nome", dto.DisplayName);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
    await _auditLog.Received(1).RecordAsync(
      AuditAction.UserUpdated, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
    await _accountEmail.DidNotReceive().SendAccountActivatedAsync(Arg.Any<AccountActivatedEmail>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_WithRolesAndSquads_SetsThem()
  {
    var role = RoleAggregate.Create("Desenvolvedor", null, null, null, Guid.NewGuid());
    var squad = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid());
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs(new[] { role }, new[] { squad });
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(
        RoleIds: new[] { role.Id.Value.ToString() },
        SquadIds: new[] { squad.Id.Value.ToString() })),
      CancellationToken.None);

    Assert.Single(dto.Roles);
    Assert.Equal("Desenvolvedor", dto.Roles[0].Name);
    Assert.Single(dto.Squads);
  }

  [Fact]
  public async Task Handle_Release_SendsActivationEmailWithDefaultLabels()
  {
    var user = UserWith(Membership(pending: true));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsPendingRelease: false),
        ActorEmail: "admin@x.com"),
      CancellationToken.None);

    Assert.False(dto.IsPendingRelease);
    await _accountEmail.Received(1).SendAccountActivatedAsync(
      Arg.Is<AccountActivatedEmail>(m =>
        m.ToEmail == "user@x.com" &&
        m.RoleLabel == "Operador (user)" &&
        m.SetupToken.Length > 0),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_Release_WithRolesAndSquads_UsesResolvedLabels()
  {
    var role = RoleAggregate.Create("Gestor", null, null, null, Guid.NewGuid());
    var squad = SquadAggregate.Create("Alfa", "alfa", null, Guid.NewGuid());
    var user = UserWith(Membership(pending: true, roles: new[] { role.Id }));
    var withSquad = user.Projects.First();
    withSquad.SetSquads(new[] { squad.Id });
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs(new[] { role }, new[] { squad });
    var handler = NewHandler();

    await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsPendingRelease: false)),
      CancellationToken.None);

    await _accountEmail.Received(1).SendAccountActivatedAsync(
      Arg.Is<AccountActivatedEmail>(m => m.RoleLabel == "Gestor" && m.SquadLabel == "Alfa"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_ReleaseEmailThrows_IsSwallowedAndReturnsDto()
  {
    var user = UserWith(Membership(pending: true));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    _accountEmail.SendAccountActivatedAsync(Arg.Any<AccountActivatedEmail>(), Arg.Any<CancellationToken>())
      .Returns<Task>(_ => throw new InvalidOperationException("smtp down"));
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsPendingRelease: false)),
      CancellationToken.None);

    Assert.False(dto.IsPendingRelease);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_PendingReleaseTrueToTrue_DoesNotSendEmail()
  {
    var user = UserWith(Membership(pending: true));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    var handler = NewHandler();

    await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsPendingRelease: true)),
      CancellationToken.None);

    await _accountEmail.DidNotReceive().SendAccountActivatedAsync(Arg.Any<AccountActivatedEmail>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_IsActiveTrue_Activates()
  {
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs();
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsActive: true)),
      CancellationToken.None);

    Assert.True(dto.IsActive);
  }

  [Fact]
  public async Task Handle_DeactivateNonAdmin_Deactivates()
  {
    var user = UserWith(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns((RoleAggregate?)null);
    StubCatalogs();
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsActive: false)),
      CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DeactivateLastAdmin_Throws()
  {
    var adminRole = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserWith(Membership(roles: new[] { adminRole.Id }));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns(adminRole);
    _repository.CountActiveByRoleIdAsync(adminRole.Id, Arg.Any<CancellationToken>()).Returns(1);
    var handler = NewHandler();

    await Assert.ThrowsAsync<CannotDeleteLastAdminException>(() =>
      handler.Handle(new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsActive: false)),
        CancellationToken.None));
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DeactivateAdminNotLast_Deactivates()
  {
    var adminRole = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserWith(Membership(roles: new[] { adminRole.Id }));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns(adminRole);
    _repository.CountActiveByRoleIdAsync(adminRole.Id, Arg.Any<CancellationToken>()).Returns(2);
    StubCatalogs();
    var handler = NewHandler();

    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(IsActive: false)),
      CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }
  /// <summary>Troca de equipes dentro do projeto do vinculo: aceita e grava.</summary>
  [Fact]
  public async Task Handle_SquadsOfMembershipProject_AreSet()
  {
    var membership = Membership();
    var user = UserWith(membership);
    var squad = SquadAggregate.Create("TAF", "taf", null, Guid.NewGuid(), membership.ProjectId);
    var global = SquadAggregate.Create("Global", "global", null, Guid.NewGuid());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs(squads: new[] { squad, global });

    var dto = await NewHandler().Handle(
      new UpdateUserCommand(user.Id.Value.ToString(),
        new UpdateUserRequest(SquadIds: new[] { squad.Id.Value.ToString(), global.Id.Value.ToString() })),
      CancellationToken.None);

    Assert.Equal(2, dto.Squads.Count);
    Assert.Equal(membership.ProjectId.Value.ToString(), dto.ProjectId);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  /// <summary>Equipe de outro projeto e recusada: o vinculo fica onde estava, com funcoes e equipes.</summary>
  [Fact]
  public async Task Handle_SquadOfOtherProject_IsRefusedAndMembershipUntouched()
  {
    var role = RoleId.CreateNew();
    var membership = Membership(roles: new[] { role });
    var own = SquadAggregate.Create("Atual", "atual", null, Guid.NewGuid(), membership.ProjectId);
    membership.SetSquads(new[] { own.Id });
    var user = UserWith(membership);
    var other = SquadAggregate.Create("TAF", "taf", null, Guid.NewGuid(), ProjectId.CreateNew());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs(squads: new[] { own, other });

    var ex = await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      new UpdateUserCommand(user.Id.Value.ToString(),
        new UpdateUserRequest(SquadIds: new[] { other.Id.Value.ToString() })),
      CancellationToken.None));

    Assert.Contains("mas este cadastro e do projeto", ex.Message);
    Assert.Equal(new[] { own.Id }, membership.SquadIds);
    Assert.Equal(new[] { role }, membership.RoleIds);
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Equipe inexistente ou recem-escolhida inativa e recusada; a inativa que o vinculo ja tinha continua aceita.</summary>
  [Fact]
  public async Task Handle_UnknownOrNewInactiveSquad_IsRefused_KeptInactiveIsAccepted()
  {
    var membership = Membership();
    var kept = SquadAggregate.Create("Antiga", "antiga", null, Guid.NewGuid(), membership.ProjectId);
    kept.Deactivate(Guid.NewGuid());
    var inactive = SquadAggregate.Create("Inativa", "inativa", null, Guid.NewGuid(), membership.ProjectId);
    inactive.Deactivate(Guid.NewGuid());
    membership.SetSquads(new[] { kept.Id });
    var user = UserWith(membership);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    StubCatalogs(squads: new[] { kept, inactive });
    var handler = NewHandler();

    await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(SquadIds: new[] { Guid.NewGuid().ToString() })),
      CancellationToken.None));
    await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(SquadIds: new[] { inactive.Id.Value.ToString() })),
      CancellationToken.None));
    var dto = await handler.Handle(
      new UpdateUserCommand(user.Id.Value.ToString(), new UpdateUserRequest(SquadIds: new[] { kept.Id.Value.ToString() })),
      CancellationToken.None);
    Assert.Single(dto.Squads);
  }
}
