using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>
/// Confere se um token do harness ainda e o vigente do vinculo (RIC-277).
///
/// <para>O token do harness nao expira, entao a assinatura sozinha nao basta: um token revogado,
/// ou substituido por um novo, continuaria valido para sempre em qualquer lugar para onde tivesse
/// sido copiado. A API chama isto so para token sem expiracao; o de login expira e segue o fluxo
/// normal, sem ida ao banco.</para>
/// </summary>
public sealed class HarnessTokenValidation
{
  private readonly IUserRepository _users;

  public HarnessTokenValidation(IUserRepository users) => _users = users;

  /// <summary>Verdadeiro quando o vinculo (pessoa x projeto do token) ainda aceita este token.</summary>
  /// <param name="userId">Claim do usuario.</param>
  /// <param name="projectId">Claim do projeto.</param>
  /// <param name="rawToken">Token apresentado, em claro.</param>
  /// <param name="ct">Cancelamento.</param>
  public async Task<bool> IsCurrentAsync(string? userId, string? projectId, string rawToken, CancellationToken ct)
  {
    if (!Guid.TryParse(userId, out var userGuid) || !Guid.TryParse(projectId, out var projectGuid))
      return false;

    var user = await _users.GetByIdAsync(new UserId(userGuid), ct);
    var membership = user?.MembershipByProject(new ProjectId(projectGuid));
    return membership is not null && membership.AcceptsHarnessToken(HarnessTokenHash.Of(rawToken));
  }
}
