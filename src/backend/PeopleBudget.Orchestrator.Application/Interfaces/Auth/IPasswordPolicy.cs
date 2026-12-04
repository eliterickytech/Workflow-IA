using PeopleBudget.Orchestrator.Application.Models.Auth;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Auth;

/// <summary>
/// Politica de senha configuravel. Aplicada em ChangePassword,
/// AdminResetPassword e CreateUser.
/// </summary>
public interface IPasswordPolicy
{
  /// <summary>
  /// Valida uma senha contra a politica configurada.
  /// Retorna result com IsValid=true se passa, false + lista de erros caso contrario.
  /// Email opcional permite politica especifica (ex.: bloquear email no proprio password).
  /// </summary>
  PasswordPolicyResult Validate(string password, string? email = null);
}
