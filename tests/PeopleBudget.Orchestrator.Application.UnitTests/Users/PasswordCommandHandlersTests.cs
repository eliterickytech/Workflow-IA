using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

// Cobre ChangePasswordCommandHandler e AdminResetPasswordCommandHandler:
// guardas de credencial, politica de senha (violacao audita) e caminho feliz.
public class PasswordCommandHandlersTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
  private readonly IPasswordPolicy _passwordPolicy = Substitute.For<IPasswordPolicy>();
  private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();

  private ChangePasswordCommandHandler NewChangeHandler()
    => new(_repository, _passwordHasher, _passwordPolicy, _auditLog);

  private AdminResetPasswordCommandHandler NewAdminResetHandler()
    => new(_repository, _passwordHasher, _passwordPolicy, _auditLog);

  private static UserAggregate UserWithHash(string? hash)
    => UserAggregate.CreateWithMembership(UserProjectMembership.Create(
      ProjectId.CreateNew(), "user@x.com", hash, null, "Usuario"));

  // ── ChangePassword ─────────────────────────────────────────────────────────

  [Theory]
  [InlineData("", "new-pass")]
  [InlineData("current", "")]
  public async Task Change_EmptyPasswords_ThrowsInvalidCredentials(string current, string next)
  {
    var handler = NewChangeHandler();
    await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
      handler.Handle(new ChangePasswordCommand(Guid.NewGuid().ToString(), new ChangePasswordRequest(current, next)),
        CancellationToken.None));
  }

  [Fact]
  public async Task Change_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewChangeHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new ChangePasswordCommand("nao-e-guid", new ChangePasswordRequest("a", "b")),
        CancellationToken.None));
  }

  [Fact]
  public async Task Change_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewChangeHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new ChangePasswordCommand(Guid.NewGuid().ToString(), new ChangePasswordRequest("a", "b")),
        CancellationToken.None));
  }

  [Fact]
  public async Task Change_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = NewChangeHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new ChangePasswordCommand(Guid.NewGuid().ToString(), new ChangePasswordRequest("a", "b")),
        CancellationToken.None));
  }

  [Fact]
  public async Task Change_NoStoredHash_ThrowsInvalidCredentials()
  {
    var user = UserWithHash(null);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewChangeHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
      handler.Handle(new ChangePasswordCommand(user.Id.Value.ToString(), new ChangePasswordRequest("a", "b")),
        CancellationToken.None));
  }

  [Fact]
  public async Task Change_WrongCurrentPassword_ThrowsInvalidCredentials()
  {
    var user = UserWithHash("stored");
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("wrong", "stored").Returns(false);
    var handler = NewChangeHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
      handler.Handle(new ChangePasswordCommand(user.Id.Value.ToString(), new ChangePasswordRequest("wrong", "new")),
        CancellationToken.None));
  }

  [Fact]
  public async Task Change_NewEqualsCurrent_ThrowsWeakAndAuditsViolation()
  {
    var user = UserWithHash("stored");
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("same", "stored").Returns(true);
    var handler = NewChangeHandler();

    await Assert.ThrowsAsync<WeakPasswordException>(() =>
      handler.Handle(new ChangePasswordCommand(user.Id.Value.ToString(), new ChangePasswordRequest("same", "same")),
        CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.PasswordPolicyViolation, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Change_PolicyRejects_ThrowsWeakAndAuditsViolation()
  {
    var user = UserWithHash("stored");
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("current", "stored").Returns(true);
    _passwordPolicy.Validate("weak", "user@x.com").Returns(PasswordPolicyResult.Fail(new[] { "too_short" }));
    var handler = NewChangeHandler();

    await Assert.ThrowsAsync<WeakPasswordException>(() =>
      handler.Handle(new ChangePasswordCommand(user.Id.Value.ToString(), new ChangePasswordRequest("current", "weak")),
        CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.PasswordPolicyViolation, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Change_HappyPath_UpdatesHashAndAudits()
  {
    var user = UserWithHash("stored");
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordHasher.Verify("current", "stored").Returns(true);
    _passwordPolicy.Validate("StrongPass1!", "user@x.com").Returns(PasswordPolicyResult.Ok());
    _passwordHasher.Hash("StrongPass1!").Returns("new-hash");
    var handler = NewChangeHandler();

    var result = await handler.Handle(
      new ChangePasswordCommand(user.Id.Value.ToString(), new ChangePasswordRequest("current", "StrongPass1!")),
      CancellationToken.None);

    Assert.Equal(Unit.Value, result);
    Assert.Equal("new-hash", user.Projects.First().PasswordHash);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
    await _auditLog.Received(1).RecordAsync(
      AuditAction.PasswordChanged, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
  }

  // ── AdminResetPassword ─────────────────────────────────────────────────────

  [Fact]
  public async Task AdminReset_EmptyPassword_ThrowsWeak()
  {
    var handler = NewAdminResetHandler();
    await Assert.ThrowsAsync<WeakPasswordException>(() =>
      handler.Handle(new AdminResetPasswordCommand(Guid.NewGuid().ToString(), new AdminResetPasswordRequest("")),
        CancellationToken.None));
  }

  [Fact]
  public async Task AdminReset_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewAdminResetHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new AdminResetPasswordCommand("nao-e-guid", new AdminResetPasswordRequest("StrongPass1!")),
        CancellationToken.None));
  }

  [Fact]
  public async Task AdminReset_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewAdminResetHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new AdminResetPasswordCommand(Guid.NewGuid().ToString(), new AdminResetPasswordRequest("StrongPass1!")),
        CancellationToken.None));
  }

  [Fact]
  public async Task AdminReset_UserWithoutMembership_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(UserAggregate.Create());
    var handler = NewAdminResetHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new AdminResetPasswordCommand(Guid.NewGuid().ToString(), new AdminResetPasswordRequest("StrongPass1!")),
        CancellationToken.None));
  }

  [Fact]
  public async Task AdminReset_PolicyRejects_ThrowsWeakAndAuditsViolation()
  {
    var user = UserWithHash("stored");
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordPolicy.Validate("weak", "user@x.com").Returns(PasswordPolicyResult.Fail(new[] { "too_short" }));
    var handler = NewAdminResetHandler();

    await Assert.ThrowsAsync<WeakPasswordException>(() =>
      handler.Handle(new AdminResetPasswordCommand(user.Id.Value.ToString(), new AdminResetPasswordRequest("weak")),
        CancellationToken.None));
    await _auditLog.Received(1).RecordAsync(
      AuditAction.PasswordPolicyViolation, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AdminReset_HappyPath_UpdatesHashAndAudits()
  {
    var user = UserWithHash("stored");
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordPolicy.Validate("StrongPass1!", "user@x.com").Returns(PasswordPolicyResult.Ok());
    _passwordHasher.Hash("StrongPass1!").Returns("new-hash");
    var handler = NewAdminResetHandler();

    var result = await handler.Handle(
      new AdminResetPasswordCommand(user.Id.Value.ToString(), new AdminResetPasswordRequest("StrongPass1!")),
      CancellationToken.None);

    Assert.Equal(Unit.Value, result);
    Assert.Equal("new-hash", user.Projects.First().PasswordHash);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
    await _auditLog.Received(1).RecordAsync(
      AuditAction.PasswordResetByAdmin, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>());
  }
}
