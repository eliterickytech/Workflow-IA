using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Auth;

// Cobre GoogleLoginCommandHandler: token invalido, login por googleId, vinculo por
// e-mail (LinkGoogle), conta inexistente (pendente) e vinculo inativo.
public class GoogleLoginCommandHandlerTests
{
  private const string GoogleId = "gid";
  private const string Email = "test@x.com";

  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IGoogleTokenValidator _validator = Substitute.For<IGoogleTokenValidator>();
  private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
  private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
  private readonly ISquadRepository _squadRepository = Substitute.For<ISquadRepository>();
  private readonly PeopleBudget.Orchestrator.Application.Interfaces.Security.ISecretProtector _protector = Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Security.ISecretProtector>();

  private GoogleLoginCommandHandler NewHandler()
    => new(_userRepository, _validator, _jwt, _roleRepository, _squadRepository,
      new HarnessTokenIssuer(_jwt, _protector, _roleRepository));

  private void StubCatalogs(IEnumerable<RoleAggregate>? roles = null)
  {
    _roleRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)(roles?.ToList() ?? new List<RoleAggregate>()));
    _squadRepository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SquadAggregate>)new List<SquadAggregate>());
  }

  private static UserProjectMembership Membership(
    string? googleId, string email = Email, bool active = true, IEnumerable<RoleId>? roles = null)
  {
    var m = UserProjectMembership.Create(ProjectId.CreateNew(), email, "hash", googleId, "Usuario", roles);
    if (!active) m.Deactivate();
    return m;
  }

  private static GoogleLoginCommand Cmd() => new(new GoogleLoginRequest("id-token"));

  private void StubValidatorOk()
    => _validator.ValidateAsync("id-token", Arg.Any<CancellationToken>())
        .Returns(new GoogleUserInfo(GoogleId, "Test@X.com", "Google Name"));

  [Fact]
  public async Task Handle_InvalidToken_ThrowsInvalidCredentials()
  {
    _validator.ValidateAsync("id-token", Arg.Any<CancellationToken>()).Returns((GoogleUserInfo?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(Cmd(), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_FoundByGoogleIdAdmin_ReturnsAdminToken()
  {
    var adminRole = RoleAggregate.Create("Administrador", null, null, null, Guid.NewGuid());
    var user = UserAggregate.CreateWithMembership(Membership(GoogleId, roles: new[] { adminRole.Id }));
    StubValidatorOk();
    _userRepository.GetByGoogleIdAsync(GoogleId, Arg.Any<CancellationToken>()).Returns(user);
    _jwt.GenerateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>())
      .Returns("jwt-token");
    _jwt.ExpiresInSeconds.Returns(3600);
    StubCatalogs(new[] { adminRole });
    var handler = NewHandler();

    var response = await handler.Handle(Cmd(), CancellationToken.None);

    Assert.Equal("jwt-token", response.Token);
    Assert.NotNull(user.Projects.First().LastLoginAt);
    await _userRepository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
    _jwt.Received(1).GenerateToken(user.Id.Value.ToString(), Email, "Usuario", "admin", Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>());
  }

  [Fact]
  public async Task Handle_LinkByEmail_LinksGoogleAndReturnsUserToken()
  {
    var role = RoleAggregate.Create("Desenvolvedor", null, null, null, Guid.NewGuid());
    var membership = Membership(googleId: null, roles: new[] { role.Id });
    var user = UserAggregate.CreateWithMembership(membership);
    StubValidatorOk();
    _userRepository.GetByGoogleIdAsync(GoogleId, Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
    _jwt.GenerateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>())
      .Returns("jwt-token");
    StubCatalogs(new[] { role });
    var handler = NewHandler();

    var response = await handler.Handle(Cmd(), CancellationToken.None);

    Assert.Equal("jwt-token", response.Token);
    Assert.Equal(GoogleId, membership.GoogleId);
    _jwt.Received(1).GenerateToken(user.Id.Value.ToString(), Email, "Usuario", "user", Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>());
  }

  /// <summary>
  /// Login pelo Google tambem emite o token do harness (RIC-277). Antes so o login por senha
  /// emitia, e quem entrava pelo Google ficava com o harness em 401 para sempre.
  /// </summary>
  [Fact]
  public async Task Handle_LoginPeloGoogle_EmiteOTokenDoHarness()
  {
    var membership = Membership(GoogleId);
    var user = UserAggregate.CreateWithMembership(membership);
    StubValidatorOk();
    _userRepository.GetByGoogleIdAsync(GoogleId, Arg.Any<CancellationToken>()).Returns(user);
    _protector.Protect(Arg.Any<string>()).Returns("token-cifrado");
    StubCatalogs();

    await NewHandler().Handle(Cmd(), CancellationToken.None);

    Assert.Equal("token-cifrado", membership.ApiTokenProtected);
    Assert.NotNull(membership.ApiTokenIssuedAt);
    _jwt.Received(1).GenerateToken(
      user.Id.Value.ToString(), Email, "Usuario", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<string?>(), true);
  }

  [Fact]
  public async Task Handle_NoUserByGoogleIdNorEmail_ThrowsPendingActivation()
  {
    StubValidatorOk();
    _userRepository.GetByGoogleIdAsync(GoogleId, Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _userRepository.GetByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<AccountPendingActivationException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _userRepository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_InactiveMembership_PersistsAndThrowsPendingActivation()
  {
    var user = UserAggregate.CreateWithMembership(Membership(GoogleId, active: false));
    StubValidatorOk();
    _userRepository.GetByGoogleIdAsync(GoogleId, Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewHandler();

    await Assert.ThrowsAsync<AccountPendingActivationException>(() => handler.Handle(Cmd(), CancellationToken.None));
    await _userRepository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }
}
