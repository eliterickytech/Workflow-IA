using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Auth;

// Cobre LoginCommandHandler: lockout previo, sucesso admin/user, e todos os
// motivos de falha de credencial (usuario/senha/pendente/inativo) + lockout pos-falha.
public class LoginCommandHandlerTests
{
  private const string Email = "test@x.com";

  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
  private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
  private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();
  private readonly IAccountLockoutService _lockout = Substitute.For<IAccountLockoutService>();
  private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
  private readonly ISquadRepository _squadRepository = Substitute.For<ISquadRepository>();
  private readonly ISecretProtector _secretProtector = Substitute.For<ISecretProtector>();

  private LoginCommandHandler NewHandler()
    => new(_userRepository, _passwordHasher, _jwt, _auditLog, _lockout, _roleRepository, _squadRepository,
      _secretProtector);

  private void StubCatalogs(IEnumerable<RoleAggregate>? roles = null)
  {
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)(roles?.ToList() ?? new List<RoleAggregate>()));
    _squadRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SquadAggregate>)new List<SquadAggregate>());
  }

  private static UserAggregate UserWith(
    string email = Email, string? hash = "hash", bool active = true, bool pending = false,
    IEnumerable<RoleId>? roles = null)
  {
    var m = UserProjectMembership.Create(
      ProjectId.CreateNew(), email, hash, null, "Usuario", roles, null, isPendingRelease: pending);
    if (!active) m.Deactivate();
    return UserAggregate.CreateWithMembership(m);
  }

  private LoginCommand Cmd(string password = "secret") => new(new LoginRequest(Email, password));

  [Fact]
  public async Task Handle_AlreadyLocked_ThrowsAccountLocked()
  {
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.Locked(DateTime.UtcNow.AddMinutes(5), "too_many"));
    var handler = NewHandler();

    await Assert.ThrowsAsync<AccountLockedException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _userRepository.DidNotReceive().GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_ValidAdmin_ReturnsTokenWithAdminRole()
  {
    var adminRole = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserWith(roles: new[] { adminRole.Id });
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("secret", "hash").Returns(true);
    _jwt.GenerateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>())
      .Returns("jwt-token");
    _jwt.ExpiresInSeconds.Returns(3600);
    StubCatalogs(new[] { adminRole });
    var handler = NewHandler();

    var response = await handler.Handle(Cmd(), CancellationToken.None);

    Assert.Equal("jwt-token", response.Token);
    Assert.Equal(3600, response.ExpiresInSeconds);
    Assert.Equal(Email, response.User.Email);
    Assert.NotNull(user.Projects.First().LastLoginAt);
    await _userRepository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
    _jwt.Received(1).GenerateToken(
      user.Id.Value.ToString(), Email, "Usuario", "admin", Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>());
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginSuccess, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_ValidNonAdmin_ReturnsTokenWithUserRole()
  {
    var role = RoleAggregate.Create("Desenvolvedor", null, null, null, Guid.NewGuid());
    var user = UserWith(roles: new[] { role.Id });
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("secret", "hash").Returns(true);
    _jwt.GenerateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>())
      .Returns("jwt-token");
    StubCatalogs(new[] { role });
    var handler = NewHandler();

    await handler.Handle(Cmd(), CancellationToken.None);

    _jwt.Received(1).GenerateToken(
      user.Id.Value.ToString(), Email, "Usuario", "user", Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>());
  }

  [Fact]
  public async Task Handle_UserNotFound_ThrowsInvalidAndAuditsReason()
  {
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.NotLocked());
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginFailed, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(),
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "user_not_found"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_MembershipEmailMismatch_ThrowsInvalidWithUserTarget()
  {
    var user = UserWith(email: "other@x.com");
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.NotLocked());
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginFailed, Arg.Any<string>(), Arg.Any<string>(),
      user.Id.Value.ToString(), Arg.Any<string>(),
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "user_not_found"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_WrongPassword_ThrowsInvalidWithReason()
  {
    var user = UserWith();
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("secret", "hash").Returns(false);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.NotLocked());
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginFailed, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(),
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "wrong_password"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_NoPasswordHash_ThrowsInvalidWithReason()
  {
    var user = UserWith(hash: null);
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.NotLocked());
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginFailed, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(),
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "no_password_hash"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_InactiveMembership_ThrowsInvalidWithReason()
  {
    var user = UserWith(active: false);
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("secret", "hash").Returns(true);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.NotLocked());
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginFailed, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(),
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "user_inactive"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_PendingRelease_ThrowsInvalidWithReason()
  {
    var user = UserWith(pending: true);
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("secret", "hash").Returns(true);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.NotLocked());
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.LoginFailed, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(),
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "pending_release"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_FailureTriggersLockout_ThrowsAccountLocked()
  {
    var user = UserWith();
    _lockout.CheckAsync(Email, Arg.Any<CancellationToken>()).Returns(LockoutStatus.NotLocked());
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("secret", "hash").Returns(false);
    _lockout.EvaluateAfterFailureAsync(Email, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(LockoutStatus.Locked(DateTime.UtcNow.AddMinutes(15), "threshold"));
    var handler = NewHandler();

    await Assert.ThrowsAsync<AccountLockedException>(() => handler.Handle(Cmd(), CancellationToken.None));
  }
}
