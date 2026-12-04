using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.Queries.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Auth;

// Cobre SetPasswordCommandHandler e ValidatePasswordSetupTokenQueryHandler:
// token vazio/invalido/expirado, politica de senha e conclusao do primeiro acesso.
public class PasswordSetupHandlersTests
{
  private const string RawToken = "raw-token";

  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
  private readonly IPasswordPolicy _passwordPolicy = Substitute.For<IPasswordPolicy>();

  private SetPasswordCommandHandler NewSetHandler()
    => new(_repository, _passwordHasher, _passwordPolicy);

  private ValidatePasswordSetupTokenQueryHandler NewValidateHandler()
    => new(_repository);

  // Replica o hashing de PasswordSetupToken (SHA-256 hex minusculo) que e internal.
  private static string HashToken(string token)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

  private static UserAggregate UserWithValidToken(out UserProjectMembership membership)
  {
    membership = UserProjectMembership.Create(
      ProjectId.CreateNew(), "user@x.com", null, null, "Usuario", null, null, isPendingRelease: true);
    membership.Release(HashToken(RawToken), DateTime.UtcNow.AddHours(1));
    return UserAggregate.CreateWithMembership(membership);
  }

  private static UserAggregate UserWithoutValidToken()
    => UserAggregate.CreateWithMembership(UserProjectMembership.Create(
      ProjectId.CreateNew(), "user@x.com", null, null, "Usuario"));

  // ── SetPassword ────────────────────────────────────────────────────────────

  [Fact]
  public async Task Set_EmptyToken_Throws()
  {
    var handler = NewSetHandler();
    await Assert.ThrowsAsync<InvalidPasswordSetupTokenException>(() =>
      handler.Handle(new SetPasswordCommand(new SetPasswordRequest("   ", "NewPass1!")), CancellationToken.None));
  }

  [Fact]
  public async Task Set_TokenHashNotFound_Throws()
  {
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((UserAggregate?)null);
    var handler = NewSetHandler();

    await Assert.ThrowsAsync<InvalidPasswordSetupTokenException>(() =>
      handler.Handle(new SetPasswordCommand(new SetPasswordRequest(RawToken, "NewPass1!")), CancellationToken.None));
  }

  [Fact]
  public async Task Set_NoMembershipWithValidToken_Throws()
  {
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(UserWithoutValidToken());
    var handler = NewSetHandler();

    await Assert.ThrowsAsync<InvalidPasswordSetupTokenException>(() =>
      handler.Handle(new SetPasswordCommand(new SetPasswordRequest(RawToken, "NewPass1!")), CancellationToken.None));
  }

  [Fact]
  public async Task Set_PolicyRejects_ThrowsWeak()
  {
    var user = UserWithValidToken(out _);
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordPolicy.Validate("weak", "user@x.com").Returns(PasswordPolicyResult.Fail(new[] { "too_short" }));
    var handler = NewSetHandler();

    await Assert.ThrowsAsync<WeakPasswordException>(() =>
      handler.Handle(new SetPasswordCommand(new SetPasswordRequest(RawToken, "weak")), CancellationToken.None));
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Set_HappyPath_CompletesSetupAndPersists()
  {
    var user = UserWithValidToken(out var membership);
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(user);
    _passwordPolicy.Validate("NewPass1!", "user@x.com").Returns(PasswordPolicyResult.Ok());
    _passwordHasher.Hash("NewPass1!").Returns("final-hash");
    var handler = NewSetHandler();

    var dto = await handler.Handle(
      new SetPasswordCommand(new SetPasswordRequest(RawToken, "NewPass1!")), CancellationToken.None);

    Assert.Equal("user@x.com", dto.Email);
    Assert.Equal("Usuario", dto.DisplayName);
    Assert.Equal("final-hash", membership.PasswordHash);
    Assert.True(membership.IsActive);
    Assert.False(membership.IsPendingRelease);
    Assert.Null(membership.PasswordSetupTokenHash);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  // ── ValidatePasswordSetupToken ─────────────────────────────────────────────

  [Fact]
  public async Task Validate_EmptyToken_Throws()
  {
    var handler = NewValidateHandler();
    await Assert.ThrowsAsync<InvalidPasswordSetupTokenException>(() =>
      handler.Handle(new ValidatePasswordSetupTokenQuery("   "), CancellationToken.None));
  }

  [Fact]
  public async Task Validate_TokenHashNotFound_Throws()
  {
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((UserAggregate?)null);
    var handler = NewValidateHandler();

    await Assert.ThrowsAsync<InvalidPasswordSetupTokenException>(() =>
      handler.Handle(new ValidatePasswordSetupTokenQuery(RawToken), CancellationToken.None));
  }

  [Fact]
  public async Task Validate_NoMembershipWithValidToken_Throws()
  {
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(UserWithoutValidToken());
    var handler = NewValidateHandler();

    await Assert.ThrowsAsync<InvalidPasswordSetupTokenException>(() =>
      handler.Handle(new ValidatePasswordSetupTokenQuery(RawToken), CancellationToken.None));
  }

  [Fact]
  public async Task Validate_HappyPath_ReturnsInfo()
  {
    var user = UserWithValidToken(out _);
    _repository.GetByPasswordSetupTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewValidateHandler();

    var dto = await handler.Handle(new ValidatePasswordSetupTokenQuery(RawToken), CancellationToken.None);

    Assert.Equal("user@x.com", dto.Email);
    Assert.Equal("Usuario", dto.DisplayName);
  }
}
