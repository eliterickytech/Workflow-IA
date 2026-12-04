using Google.Apis.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
namespace PeopleBudget.Orchestrator.Infrastructure.Auth;

/// <summary>Valida o ID token do Google Sign-In: confere a assinatura e o audience
/// (Google:ClientId) e, quando configurado, restringe ao dominio corporativo
/// (Google:HostedDomain, ex.: totvs.com.br). Retorna null em qualquer falha
/// (token invalido, email nao verificado, dominio nao permitido, sem config).</summary>
public class GoogleTokenValidator : IGoogleTokenValidator
{
  private readonly IConfiguration _configuration;
  private readonly ILogger<GoogleTokenValidator> _logger;

  public GoogleTokenValidator(IConfiguration configuration, ILogger<GoogleTokenValidator> logger)
  {
    _configuration = configuration;
    _logger = logger;
  }

  public async Task<GoogleUserInfo?> ValidateAsync(string idToken, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(idToken))
      return null;

    var clientId = _configuration["Google:ClientId"];
    if (string.IsNullOrWhiteSpace(clientId))
    {
      _logger.LogWarning("Login com Google nao configurado (Google:ClientId ausente).");
      return null;
    }

    var hostedDomain = _configuration["Google:HostedDomain"];

    try
    {
      var settings = new GoogleJsonWebSignature.ValidationSettings
      {
        Audience = new[] { clientId }
      };
      if (!string.IsNullOrWhiteSpace(hostedDomain))
        settings.HostedDomain = hostedDomain;

      var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);

      if (payload.EmailVerified != true || string.IsNullOrWhiteSpace(payload.Email))
      {
        _logger.LogWarning("Token Google sem email verificado.");
        return null;
      }

      if (!string.IsNullOrWhiteSpace(hostedDomain) &&
          !payload.Email.EndsWith("@" + hostedDomain, StringComparison.OrdinalIgnoreCase))
      {
        _logger.LogWarning("Email {Email} fora do dominio permitido {Domain}.", payload.Email, hostedDomain);
        return null;
      }

      var name = string.IsNullOrWhiteSpace(payload.Name) ? payload.Email : payload.Name;
      return new GoogleUserInfo(payload.Subject, payload.Email, name);
    }
    catch (InvalidJwtException ex)
    {
      _logger.LogWarning(ex, "Token Google invalido.");
      return null;
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Falha ao validar token Google.");
      return null;
    }
  }
}
