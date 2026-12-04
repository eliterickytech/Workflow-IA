using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Auth;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Auth;

/// <summary>
/// Emissao da identidade que o processo filho recebe no ambiente (RIC-260).
///
/// <para>O que precisa ficar provado aqui e o ESCOPO: o token sai amarrado ao projeto daquela
/// execucao, e nao ha emissao sem vinculo. Enquanto a credencial vinha do arquivo em
/// <c>~/.peoplebudget/sessions</c>, qualquer processo da maquina lia o Bearer do ultimo login,
/// com o escopo que ele tivesse.</para>
/// </summary>
public class JwtSessionTokenIssuerTests
{
  private const string Email = "dona@totvs.com.br";

  private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private readonly Guid _userId = Guid.NewGuid();
  private readonly Guid _projectId = Guid.NewGuid();

  private JwtSessionTokenIssuer NewIssuer()
    => new(_jwt, _users, NullLogger<JwtSessionTokenIssuer>.Instance);

  /// <summary>Registra no repositorio um usuario com vinculo no projeto informado.</summary>
  /// <param name="projectId">Projeto do vinculo.</param>
  private void UserBelongsTo(Guid projectId)
  {
    var membership = UserProjectMembership.Create(
      new ProjectId(projectId), Email, "hash", null, "Dona da Sessao", null, null);
    var user = User.CreateWithMembership(membership);

    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _jwt.GenerateToken(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<string?>())
      .Returns("jwt-emitido");
  }

  [Fact]
  public async Task WithMembership_IssuesTheSessionIdentity()
  {
    UserBelongsTo(_projectId);

    var variables = await NewIssuer().IssueAsync(_userId, _projectId);

    Assert.Equal("jwt-emitido", variables[UserSessionFile.TokenKey]);
    Assert.Equal(_userId.ToString(), variables[UserSessionFile.UserIdKey]);
    Assert.Equal(Email, variables[UserSessionFile.EmailKey]);
  }

  /// <summary>
  /// O token sai com o projeto da EXECUCAO. E o que faz o recorte por projeto do catalog-sync
  /// valer tambem para o que o processo filho enxerga.
  /// </summary>
  [Fact]
  public async Task TokenCarriesTheProjectOfTheExecution()
  {
    UserBelongsTo(_projectId);

    await NewIssuer().IssueAsync(_userId, _projectId);

    _jwt.Received(1).GenerateToken(
      _userId.ToString(), Email, Arg.Any<string>(), Arg.Any<string>(),
      _projectId.ToString(), Arg.Any<bool>(), Arg.Any<string?>());
  }

  /// <summary>
  /// Sem vinculo nao ha identidade legitima a emitir. O retorno vazio faz o hook falhar com
  /// "sessao ausente" — diagnostico que aponta o spawn — em vez de agir com escopo inventado.
  /// </summary>
  [Fact]
  public async Task WithoutMembershipInTheProject_IssuesNothing()
  {
    UserBelongsTo(Guid.NewGuid());

    var variables = await NewIssuer().IssueAsync(_userId, _projectId);

    Assert.Empty(variables);
  }

  [Fact]
  public async Task WhenTheUserDoesNotExist_IssuesNothing()
  {
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((User?)null);

    var variables = await NewIssuer().IssueAsync(_userId, _projectId);

    Assert.Empty(variables);
  }

  /// <summary>
  /// A validade e curta de proposito: a credencial existe para a duracao de uma execucao, nao
  /// para a jornada do usuario. Vazamento do ambiente tem janela de horas, nao de dias.
  /// </summary>
  [Fact]
  public async Task ExpiryIsShortLived()
  {
    UserBelongsTo(_projectId);

    var variables = await NewIssuer().IssueAsync(_userId, _projectId);

    var expiresAt = DateTimeOffset.Parse(variables[UserSessionFile.ExpiresAtKey]);
    Assert.InRange(expiresAt, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(5));
  }
}
