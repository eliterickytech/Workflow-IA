using PeopleBudget.Orchestrator.Application.Models.Auth;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Auth;

public interface IJwtTokenService
{
  /// <param name="neverExpires">Emite o token SEM claim de expiracao (RIC-267). Serve a credencial
  /// que os hooks e o MCP leem do perfil local: eles rodam fora de qualquer sessao e nao tem
  /// como renovar nada. Token de sessao do Portal continua expirando — quem quer o perpetuo pede.</param>
  string GenerateToken(string userId, string email, string displayName, string role, string? projectId = null, bool isGlobalAdmin = false, string? profile = null, bool neverExpires = false);
  int ExpiresInSeconds { get; }
}
