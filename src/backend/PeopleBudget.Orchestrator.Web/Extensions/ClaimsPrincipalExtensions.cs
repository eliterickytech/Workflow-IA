using System.Security.Claims;

namespace PeopleBudget.Orchestrator.Web.Extensions;

/// <summary>
/// Helpers para extrair identidade/perfil do usuario autenticado a partir dos
/// claims do JWT, e calcular o escopo de visibilidade das execucoes.
/// </summary>
public static class ClaimsPrincipalExtensions
{
  public static string? GetUserId(this ClaimsPrincipal user)
    => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");

  public static string? GetEmail(this ClaimsPrincipal user)
    => user.FindFirstValue(ClaimTypes.Email) ?? user.FindFirstValue("email");

  /// <summary>Codigo canonico do perfil de administrador de projeto (claim role).</summary>
  public const string AdminRoleCode = "admin";

  public static bool IsAdmin(this ClaimsPrincipal user)
  {
    var role = user.FindFirstValue(ClaimTypes.Role) ?? user.FindFirstValue("role");
    return string.Equals(role, AdminRoleCode, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>Projeto ativo da sessao (claim <c>projectId</c> do JWT). Fonte unica
  /// para o escopo por projeto — antes reimplementado por controller.</summary>
  public static string? GetProjectId(this ClaimsPrincipal user)
    => user.FindFirstValue("projectId");

  /// <summary>Administrador Global (claim <c>globalAdmin</c>): enxerga todos os
  /// projetos, ignorando o escopo por projeto.</summary>
  public static bool IsGlobalAdmin(this ClaimsPrincipal user)
    => string.Equals(user.FindFirstValue("globalAdmin"), "true", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Escopo de visibilidade: admin enxerga todas as execucoes (null = sem
  /// filtro); demais perfis ficam restritos as proprias (retorna o userId).
  /// </summary>
  public static string? ScopeUserId(this ClaimsPrincipal user)
    => user.IsAdmin() ? null : user.GetUserId();
}
