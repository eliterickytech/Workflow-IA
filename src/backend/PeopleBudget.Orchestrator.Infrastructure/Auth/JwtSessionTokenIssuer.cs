using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.Auth;

/// <summary>
/// Emite a identidade da sessao para o ambiente do processo filho, a partir do vinculo do
/// usuario com o projeto (RIC-260).
///
/// <para>O token sai com o mesmo <c>projectId</c> da execucao, e nao o do navegador: o
/// processo herda exatamente o escopo daquele spawn. E o que faz o recorte por projeto do
/// catalog-sync valer tambem para o que o <c>ma-hooks</c> enxerga.</para>
///
/// <para>Sem vinculo entre usuario e projeto nao ha identidade legitima a emitir, e o
/// retorno e vazio. O hook entao falha com "sessao ausente" — diagnostico honesto, que
/// aponta o spawn — em vez de agir com um escopo inventado.</para>
/// </summary>
public sealed class JwtSessionTokenIssuer : ISessionTokenIssuer
{
  /// <summary>
  /// Validade da credencial do processo. Curta de proposito: ela existe para a duracao de uma
  /// execucao, nao para a jornada do usuario. Vazamento do ambiente de um processo tem janela
  /// de horas, nao de dias.
  /// </summary>
  private static readonly TimeSpan Lifetime = TimeSpan.FromHours(4);

  private readonly IJwtTokenService _jwt;
  private readonly IUserRepository _users;
  private readonly ILogger<JwtSessionTokenIssuer> _logger;

  public JwtSessionTokenIssuer(
    IJwtTokenService jwt,
    IUserRepository users,
    ILogger<JwtSessionTokenIssuer> logger)
  {
    _jwt = jwt;
    _users = users;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyDictionary<string, string>> IssueAsync(
    Guid userId,
    Guid projectId,
    CancellationToken ct = default)
  {
    var user = await _users.GetByIdAsync(new UserId(userId), ct);
    var membership = user?.Projects.FirstOrDefault(p => p.ProjectId.Value == projectId);

    if (membership is null)
    {
      _logger.LogWarning(
        "Sessao nao emitida: usuario {UserId} sem vinculo com o projeto {ProjectId}.",
        userId, projectId);
      return new Dictionary<string, string>(StringComparer.Ordinal);
    }

    var expiresAt = DateTimeOffset.UtcNow.Add(Lifetime);
    var token = _jwt.GenerateToken(
      userId.ToString(),
      membership.Email,
      membership.DisplayName,
      role: "user",
      projectId: projectId.ToString());

    return new Dictionary<string, string>(StringComparer.Ordinal)
    {
      [UserSessionFile.TokenKey] = token,
      [UserSessionFile.UserIdKey] = userId.ToString(),
      [UserSessionFile.EmailKey] = membership.Email,
      [UserSessionFile.ExpiresAtKey] = expiresAt.ToString("O"),
      [UserSessionFile.SessionUserEnvVar] = userId.ToString()
    };
  }
}
