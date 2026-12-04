using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using PeopleBudget.Orchestrator.Application.Commands.Auth;

namespace PeopleBudget.Orchestrator.API.Authentication;

/// <summary>
/// Recusa token do harness revogado ou substituido (RIC-277). Roda depois da assinatura ser
/// validada, e so para token SEM expiracao - o do harness. O de login expira sozinho e segue sem
/// ida ao banco.
/// </summary>
public static class HarnessTokenRevocation
{
  /// <summary>Evento <c>OnTokenValidated</c> do JwtBearer.</summary>
  /// <param name="context">Contexto do JwtBearer, com o token ja validado.</param>
  public static async Task CheckAsync(TokenValidatedContext context)
  {
    var (validTo, raw) = context.SecurityToken switch
    {
      JsonWebToken json => (json.ValidTo, json.EncodedToken),
      JwtSecurityToken jwt => (jwt.ValidTo, jwt.RawData),
      _ => (DateTime.MaxValue, null),
    };

    if (validTo != DateTime.MinValue || raw is null)
      return;

    var principal = context.Principal;
    var validation = context.HttpContext.RequestServices.GetRequiredService<HarnessTokenValidation>();
    var current = await validation.IsCurrentAsync(
      principal?.FindFirstValue(ClaimTypes.NameIdentifier),
      principal?.FindFirstValue("projectId"),
      raw,
      context.HttpContext.RequestAborted);

    if (!current)
      context.Fail("Token do harness revogado ou substituido. Gere outro no Portal (Configuracao pessoal > Token do harness).");
  }
}
