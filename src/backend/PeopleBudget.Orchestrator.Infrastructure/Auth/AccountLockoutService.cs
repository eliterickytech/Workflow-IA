using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Auth;

/// <summary>
/// Stateless lockout service: consulta audit_logs para decidir bloqueio.
/// Nao persiste estado adicional — a propria colecao audit_logs (com
/// account_locked / account_unlocked) e a fonte da verdade.
///
/// Algoritmo de CheckAsync:
///   1) ultimo account_unlocked = U (instante do desbloqueio explicito; pode ser null)
///   2) ultimo account_locked = L (com LockedUntil em Details["locked_until"])
///   3) Se L existe AND L > U AND DateTime.UtcNow &lt; L.LockedUntil -> Locked
///   4) Caso contrario -> NotLocked
///
/// Algoritmo de EvaluateAfterFailureAsync:
///   1) ultimo account_unlocked = U
///   2) Contar login_failed do email desde max(U, agora - LongWindowMinutes)
///   3) Se atingir LongFailureThreshold -> bloquear por LongLockMinutes
///   4) Senao, contar desde max(U, agora - ShortWindowMinutes)
///   5) Se atingir ShortFailureThreshold -> bloquear por ShortLockMinutes
/// </summary>
public class AccountLockoutService : IAccountLockoutService
{
  private readonly IAuditLogRepository _auditRepo;
  private readonly IAuditLogService _auditService;
  private readonly LockoutOptions _options;

  public AccountLockoutService(
    IAuditLogRepository auditRepo,
    IAuditLogService auditService,
    IOptions<LockoutOptions> options)
  {
    _auditRepo = auditRepo;
    _auditService = auditService;
    _options = options.Value;
  }

  public async Task<LockoutStatus> CheckAsync(string email, CancellationToken ct = default)
  {
    if (!_options.Enabled || string.IsNullOrWhiteSpace(email))
      return LockoutStatus.NotLocked();

    var normalized = email.Trim().ToLowerInvariant();

    var lastUnlock = await _auditRepo.GetLatestByActionAndTargetEmailAsync(
      AuditAction.AccountUnlocked, normalized, ct);

    var lastLock = await _auditRepo.GetLatestByActionAndTargetEmailAsync(
      AuditAction.AccountLocked, normalized, ct);

    if (lastLock == null)
      return LockoutStatus.NotLocked();

    if (lastUnlock != null && lastUnlock.Timestamp >= lastLock.Timestamp)
      return LockoutStatus.NotLocked();

    if (!lastLock.Details.TryGetValue("locked_until", out var lockedUntilStr))
      return LockoutStatus.NotLocked();

    if (!DateTime.TryParse(lockedUntilStr, null, System.Globalization.DateTimeStyles.RoundtripKind, out var lockedUntil))
      return LockoutStatus.NotLocked();

    if (lockedUntil <= DateTime.UtcNow)
      return LockoutStatus.NotLocked();

    var reason = lastLock.Details.TryGetValue("reason", out var r) ? r : "too_many_failed_logins";
    return LockoutStatus.Locked(lockedUntil, reason);
  }

  public async Task<LockoutStatus> EvaluateAfterFailureAsync(
    string email,
    string? userId,
    CancellationToken ct = default)
  {
    if (!_options.Enabled || string.IsNullOrWhiteSpace(email))
      return LockoutStatus.NotLocked();

    var normalized = email.Trim().ToLowerInvariant();
    var now = DateTime.UtcNow;

    var lastUnlock = await _auditRepo.GetLatestByActionAndTargetEmailAsync(
      AuditAction.AccountUnlocked, normalized, ct);

    DateTime SinceFor(int windowMinutes)
    {
      var windowStart = now.AddMinutes(-windowMinutes);
      return lastUnlock != null && lastUnlock.Timestamp > windowStart
        ? lastUnlock.Timestamp
        : windowStart;
    }

    var longCount = await _auditRepo.CountByActionAndTargetEmailAsync(
      AuditAction.LoginFailed, normalized, SinceFor(_options.LongWindowMinutes), ct);

    if (longCount >= _options.LongFailureThreshold)
    {
      var until = now.AddMinutes(_options.LongLockMinutes);
      await RecordLockAsync(normalized, userId, until, "long_window_threshold_exceeded", longCount, ct);
      return LockoutStatus.Locked(until, "long_window_threshold_exceeded");
    }

    var shortCount = await _auditRepo.CountByActionAndTargetEmailAsync(
      AuditAction.LoginFailed, normalized, SinceFor(_options.ShortWindowMinutes), ct);

    if (shortCount >= _options.ShortFailureThreshold)
    {
      var until = now.AddMinutes(_options.ShortLockMinutes);
      await RecordLockAsync(normalized, userId, until, "short_window_threshold_exceeded", shortCount, ct);
      return LockoutStatus.Locked(until, "short_window_threshold_exceeded");
    }

    return LockoutStatus.NotLocked();
  }

  public async Task UnlockAsync(
    string targetEmail,
    string targetUserId,
    string actorUserId,
    string actorEmail,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(targetEmail))
      throw new ArgumentException("Target email is required.", nameof(targetEmail));

    var normalized = targetEmail.Trim().ToLowerInvariant();

    await _auditService.RecordAsync(
      action: AuditAction.AccountUnlocked,
      actorUserId: actorUserId,
      actorEmail: actorEmail,
      targetUserId: string.IsNullOrWhiteSpace(targetUserId) ? null : targetUserId,
      targetEmail: normalized,
      details: new Dictionary<string, string>
      {
        ["unlocked_at"] = DateTime.UtcNow.ToString("o"),
      },
      ct: ct);
  }

  private Task RecordLockAsync(
    string targetEmail,
    string? targetUserId,
    DateTime lockedUntil,
    string reason,
    int failureCount,
    CancellationToken ct)
  {
    return _auditService.RecordAsync(
      action: AuditAction.AccountLocked,
      actorUserId: "system",
      actorEmail: "system",
      targetUserId: targetUserId,
      targetEmail: targetEmail,
      details: new Dictionary<string, string>
      {
        ["locked_until"] = lockedUntil.ToString("o"),
        ["reason"] = reason,
        ["failure_count"] = failureCount.ToString(),
      },
      ct: ct);
  }
}
