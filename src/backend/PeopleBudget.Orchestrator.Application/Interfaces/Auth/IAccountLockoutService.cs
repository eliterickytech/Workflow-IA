using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Configuration;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Auth;

/// <summary>
/// Servico de account lockout baseado em consultas ao audit log.
/// Politica: N falhas em janela X minutos -> bloqueio por Y minutos.
/// Politica em 2 niveis (curto e longo) — configuravel via LockoutOptions.
///
/// Sem cache: cada CheckAsync executa 1 query indexada em audit_logs.
/// Refinamento futuro: cache em memoria com invalidacao por evento.
/// </summary>
public interface IAccountLockoutService
{
  /// <summary>
  /// Verifica se a conta esta bloqueada no momento.
  /// Retorna LockoutStatus com IsLocked, LockedUntil e Reason.
  /// Chamado pelo LoginCommandHandler ANTES de validar credencial.
  /// </summary>
  Task<LockoutStatus> CheckAsync(string email, CancellationToken ct = default);

  /// <summary>
  /// Apos uma falha de login, verifica se atingiu threshold e grava
  /// audit account_locked se aplicavel. Retorna o status final.
  /// Chamado pelo LoginCommandHandler APOS gravar login_failed.
  /// </summary>
  Task<LockoutStatus> EvaluateAfterFailureAsync(
    string email,
    string? userId,
    CancellationToken ct = default);

  /// <summary>
  /// Desbloqueia explicitamente a conta (admin only).
  /// Grava audit account_unlocked com actor.
  /// </summary>
  Task UnlockAsync(
    string targetEmail,
    string targetUserId,
    string actorUserId,
    string actorEmail,
    CancellationToken ct = default);
}
