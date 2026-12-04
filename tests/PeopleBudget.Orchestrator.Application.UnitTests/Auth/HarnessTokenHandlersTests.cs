using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Auth;

/// <summary>
/// Token do harness por pessoa e por projeto (RIC-277): gera, revoga e informa a situacao do
/// vinculo do PROPRIO usuario no projeto do login, nunca de outro projeto.
/// </summary>
public class HarnessTokenHandlersTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
  private readonly ISecretProtector _protector = Substitute.For<ISecretProtector>();
  private readonly IRoleRepository _roles = Substitute.For<IRoleRepository>();
  private readonly PeopleBudget.Orchestrator.Application.Interfaces.Materialization.IHarnessTokenFile _file =
    Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Materialization.IHarnessTokenFile>();

  public HarnessTokenHandlersTests()
  {
    _roles.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<RoleAggregate>)new List<RoleAggregate>());
    _jwt.GenerateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<bool>())
      .Returns("jwt");
    _protector.Protect("jwt").Returns("jwt-cifrado");
  }

  private HarnessTokenHandlers Sut() => new(_users, new HarnessTokenIssuer(_jwt, _protector, _roles, _file), _file);

  private (UserAggregate User, UserProjectMembership Folha, UserProjectMembership Taf) UserWithTwoProjects()
  {
    var folha = UserProjectMembership.Create(ProjectId.CreateNew(), "ricardo@folha", "hash", null, "Ricardo", null);
    var taf = UserProjectMembership.Create(ProjectId.CreateNew(), "ricardo@taf", "hash", null, "Ricardo", null);
    var user = UserAggregate.CreateWithMembership(folha);
    user.AddMembership(taf);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    return (user, folha, taf);
  }

  [Fact]
  public async Task Gerar_GravaTokenSemValidadeSoNoVinculoDoProjetoDoLogin()
  {
    var (user, folha, taf) = UserWithTwoProjects();

    var status = await Sut().Handle(
      new GenerateHarnessTokenCommand(user.Id.Value.ToString(), taf.ProjectId.Value.ToString()), CancellationToken.None);

    Assert.True(status.HasToken);
    Assert.Equal("ricardo@taf", status.Email);
    Assert.Equal("jwt-cifrado", taf.ApiTokenProtected);
    Assert.Null(folha.ApiTokenProtected);
    _jwt.Received(1).GenerateToken(
      user.Id.Value.ToString(), "ricardo@taf", "Ricardo", "user", taf.ProjectId.Value.ToString(), false, null, true);
    Assert.Equal(HarnessTokenHash.Of("jwt"), taf.ApiTokenHash);
    await _file.Received(1).WriteAsync(taf.ProjectId.Value, "ricardo@taf", "jwt-cifrado", Arg.Any<CancellationToken>());
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Revogar_ApagaOTokenDoVinculo()
  {
    var (user, folha, _) = UserWithTwoProjects();
    folha.SetApiToken("antigo");

    var status = await Sut().Handle(
      new RevokeHarnessTokenCommand(user.Id.Value.ToString(), folha.ProjectId.Value.ToString()), CancellationToken.None);

    Assert.False(status.HasToken);
    Assert.Null(folha.ApiTokenProtected);
    Assert.Null(folha.ApiTokenIssuedAt);
    await _file.Received(1).RemoveAsync(folha.ProjectId.Value, folha.Email, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Situacao_NaoDevolveOToken()
  {
    var (user, folha, _) = UserWithTwoProjects();
    folha.SetApiToken("segredo");

    var status = await Sut().Handle(
      new GetHarnessTokenStatusQuery(user.Id.Value.ToString(), folha.ProjectId.Value.ToString()), CancellationToken.None);

    Assert.True(status.HasToken);
    Assert.DoesNotContain("segredo", status.ToString());
  }

  [Fact]
  public async Task ProjetoSemVinculo_Recusa()
  {
    var (user, _, _) = UserWithTwoProjects();

    await Assert.ThrowsAsync<DomainException>(() => Sut().Handle(
      new GenerateHarnessTokenCommand(user.Id.Value.ToString(), Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task TokenSemProjeto_Recusa_EmVezDeCairNoPrimeiroVinculo()
  {
    var (user, folha, _) = UserWithTwoProjects();

    await Assert.ThrowsAsync<DomainException>(() => Sut().Handle(
      new GenerateHarnessTokenCommand(user.Id.Value.ToString(), null), CancellationToken.None));
    Assert.Null(folha.ApiTokenProtected);
  }
}

/// <summary>
/// Revogacao real do token do harness (RIC-277): o token nao expira, entao a API so o aceita
/// enquanto o hash bater com o do vinculo.
/// </summary>
public class HarnessTokenValidationTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private (UserAggregate User, UserProjectMembership Membership) User()
  {
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "r@x", "hash", null, "R", null);
    var user = UserAggregate.CreateWithMembership(membership);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    return (user, membership);
  }

  private Task<bool> Check(UserAggregate user, UserProjectMembership membership, string raw)
    => new HarnessTokenValidation(_users).IsCurrentAsync(
      user.Id.Value.ToString(), membership.ProjectId.Value.ToString(), raw, CancellationToken.None);

  [Fact]
  public async Task TokenVigente_Aceita()
  {
    var (user, membership) = User();
    membership.SetApiToken("cifrado", HarnessTokenHash.Of("token-a"));

    Assert.True(await Check(user, membership, "token-a"));
  }

  [Fact]
  public async Task TokenSubstituido_Recusa()
  {
    var (user, membership) = User();
    membership.SetApiToken("cifrado", HarnessTokenHash.Of("token-b"));

    Assert.False(await Check(user, membership, "token-a"));
  }

  [Fact]
  public async Task TokenRevogado_Recusa()
  {
    var (user, membership) = User();
    membership.SetApiToken("cifrado", HarnessTokenHash.Of("token-a"));
    membership.SetApiToken(null);

    Assert.False(await Check(user, membership, "token-a"));
  }

  [Fact]
  public async Task VinculoAntigoSemHash_AceitaEnquantoHouverToken()
  {
    var (user, membership) = User();
    membership.SetApiToken("cifrado");

    Assert.True(await Check(user, membership, "qualquer"));
  }

  [Fact]
  public async Task ClaimsInvalidas_Recusa()
    => Assert.False(await new HarnessTokenValidation(_users).IsCurrentAsync("x", null, "t", CancellationToken.None));
}
