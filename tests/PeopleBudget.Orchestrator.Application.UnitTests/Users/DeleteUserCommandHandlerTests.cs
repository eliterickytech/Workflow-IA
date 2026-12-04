using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

// Cobre DeleteUserCommandHandler: id invalido, ausencia, guarda de ultimo admin,
// remocao de vinculo (multi-membership -> Update) vs remocao do doc (Delete).
public class DeleteUserCommandHandlerTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
  private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();

  private DeleteUserCommandHandler NewHandler()
    => new(_repository, _roleRepository, _auditLog);

  private static UserProjectMembership Membership(string email = "user@x.com", IEnumerable<RoleId>? roles = null)
    => UserProjectMembership.Create(ProjectId.CreateNew(), email, "hash", null, "Usuario", roles);

  [Fact]
  public async Task Handle_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new DeleteUserCommand("nao-e-guid"), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new DeleteUserCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new DeleteUserCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_LastAdmin_Throws()
  {
    var adminRole = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(roles: new[] { adminRole.Id }));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns(adminRole);
    _repository.CountActiveByRoleIdAsync(adminRole.Id, Arg.Any<CancellationToken>()).Returns(1);
    var handler = NewHandler();

    await Assert.ThrowsAsync<CannotDeleteLastAdminException>(() =>
      handler.Handle(new DeleteUserCommand(user.Id.Value.ToString()), CancellationToken.None));
    await _repository.DidNotReceive().DeleteAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_AdminNotLast_DeletesUser()
  {
    var adminRole = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(roles: new[] { adminRole.Id }));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns(adminRole);
    _repository.CountActiveByRoleIdAsync(adminRole.Id, Arg.Any<CancellationToken>()).Returns(3);
    var handler = NewHandler();

    var result = await handler.Handle(new DeleteUserCommand(user.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(Unit.Value, result);
    await _repository.Received(1).DeleteAsync(user.Id, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_SingleMembership_DeletesDocAndAudits()
  {
    var user = UserAggregate.CreateWithMembership(Membership());
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns((RoleAggregate?)null);
    var handler = NewHandler();

    await handler.Handle(new DeleteUserCommand(user.Id.Value.ToString()), CancellationToken.None);

    await _repository.Received(1).DeleteAsync(user.Id, Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
    await _auditLog.Received(1).RecordAsync(
      AuditAction.UserDeleted, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_MultipleMemberships_RemovesLinkAndUpdates()
  {
    var m1 = Membership("first@x.com");
    var m2 = Membership("second@x.com");
    var user = UserAggregate.CreateWithMembership(m1);
    user.AddMembership(m2);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, Arg.Any<CancellationToken>()).Returns((RoleAggregate?)null);
    var handler = NewHandler();

    // ProjectId aponta para o vinculo m1: remove so ele e persiste (Update).
    await handler.Handle(
      new DeleteUserCommand(user.Id.Value.ToString(), ProjectId: m1.ProjectId.Value.ToString()),
      CancellationToken.None);

    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().DeleteAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
    Assert.Equal(1, user.MembershipCount);
  }
}
