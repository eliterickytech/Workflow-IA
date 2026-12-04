using System.Reflection;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Auth;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Auth;

// Cobre CheckAsync (todos os ramos de decisao de bloqueio), EvaluateAfterFailureAsync
// (janelas curta/longa, SinceFor com/sem unlock recente) e UnlockAsync. Os audit
// logs sao mockados; AuditLog e construido via factory + reflection no Timestamp
// (setter privado) para controlar a ordem temporal.
public class AccountLockoutServiceTests
{
  private const string Email = "User@Test.com";
  private const string Normalized = "user@test.com";

  private readonly IAuditLogRepository _repo = Substitute.For<IAuditLogRepository>();
  private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

  private AccountLockoutService Build(LockoutOptions? options = null)
    => new(_repo, _audit, Options.Create(options ?? new LockoutOptions()));

  // ---- helpers de AuditLog -------------------------------------------------

  private static AuditLog Lock(DateTime timestamp, string? lockedUntilIso, string? reason = null)
  {
    var log = AuditLog.Create(AuditAction.AccountLocked, "system", "system", targetEmail: Normalized);
    SetTimestamp(log, timestamp);
    if (lockedUntilIso != null) log.Details["locked_until"] = lockedUntilIso;
    if (reason != null) log.Details["reason"] = reason;
    return log;
  }

  private static AuditLog Unlock(DateTime timestamp)
  {
    var log = AuditLog.Create(AuditAction.AccountUnlocked, "system", "system", targetEmail: Normalized);
    SetTimestamp(log, timestamp);
    return log;
  }

  private static void SetTimestamp(AuditLog log, DateTime ts)
  {
    // Timestamp e definido como UtcNow em Create; sobrescreve via backing field
    // para tornar a ordem temporal deterministica no teste.
    var field = typeof(AuditLog).GetField("<Timestamp>k__BackingField",
      BindingFlags.Instance | BindingFlags.NonPublic);
    field!.SetValue(log, ts);
  }

  private void StubLatest(AuditLog? unlock, AuditLog? theLock)
  {
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountUnlocked, Normalized, Arg.Any<CancellationToken>())
      .Returns(unlock);
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountLocked, Normalized, Arg.Any<CancellationToken>())
      .Returns(theLock);
  }

  // ---- CheckAsync ----------------------------------------------------------

  [Fact]
  public async Task Check_WhenDisabled_ReturnsNotLocked()
  {
    var status = await Build(new LockoutOptions { Enabled = false }).CheckAsync(Email);

    Assert.False(status.IsLocked);
    await _repo.DidNotReceive().GetLatestByActionAndTargetEmailAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task Check_WhenEmailBlank_ReturnsNotLocked(string? email)
  {
    var status = await Build().CheckAsync(email!);

    Assert.False(status.IsLocked);
  }

  [Fact]
  public async Task Check_WhenNoLock_ReturnsNotLocked()
  {
    StubLatest(unlock: null, theLock: null);

    Assert.False((await Build().CheckAsync(Email)).IsLocked);
  }

  [Fact]
  public async Task Check_WhenUnlockNewerThanLock_ReturnsNotLocked()
  {
    var now = DateTime.UtcNow;
    StubLatest(
      unlock: Unlock(now),
      theLock: Lock(now.AddMinutes(-10), now.AddMinutes(30).ToString("o")));

    Assert.False((await Build().CheckAsync(Email)).IsLocked);
  }

  [Fact]
  public async Task Check_WhenLockHasNoLockedUntil_ReturnsNotLocked()
  {
    StubLatest(unlock: null, theLock: Lock(DateTime.UtcNow, lockedUntilIso: null));

    Assert.False((await Build().CheckAsync(Email)).IsLocked);
  }

  [Fact]
  public async Task Check_WhenLockedUntilUnparseable_ReturnsNotLocked()
  {
    StubLatest(unlock: null, theLock: Lock(DateTime.UtcNow, "nao-eh-data"));

    Assert.False((await Build().CheckAsync(Email)).IsLocked);
  }

  [Fact]
  public async Task Check_WhenLockExpired_ReturnsNotLocked()
  {
    var now = DateTime.UtcNow;
    StubLatest(unlock: null, theLock: Lock(now, now.AddMinutes(-5).ToString("o")));

    Assert.False((await Build().CheckAsync(Email)).IsLocked);
  }

  [Fact]
  public async Task Check_WhenLockedAndReasonPresent_ReturnsLockedWithReason()
  {
    var now = DateTime.UtcNow;
    var until = now.AddMinutes(30);
    StubLatest(unlock: null, theLock: Lock(now, until.ToString("o"), reason: "short_window_threshold_exceeded"));

    var status = await Build().CheckAsync(Email);

    Assert.True(status.IsLocked);
    Assert.Equal("short_window_threshold_exceeded", status.Reason);
    Assert.NotNull(status.LockedUntil);
  }

  [Fact]
  public async Task Check_WhenLockedWithoutReason_UsesDefaultReason()
  {
    var now = DateTime.UtcNow;
    StubLatest(unlock: null, theLock: Lock(now, now.AddMinutes(30).ToString("o")));

    var status = await Build().CheckAsync(Email);

    Assert.True(status.IsLocked);
    Assert.Equal("too_many_failed_logins", status.Reason);
  }

  [Fact]
  public async Task Check_WhenOlderUnlockThanLock_StillEvaluatesLock()
  {
    var now = DateTime.UtcNow;
    // Unlock ANTES do lock: nao neutraliza o bloqueio vigente.
    StubLatest(
      unlock: Unlock(now.AddMinutes(-30)),
      theLock: Lock(now.AddMinutes(-1), now.AddMinutes(30).ToString("o"), reason: "long_window_threshold_exceeded"));

    Assert.True((await Build().CheckAsync(Email)).IsLocked);
  }

  // ---- EvaluateAfterFailureAsync ------------------------------------------

  private static LockoutOptions Thresholds() => new()
  {
    Enabled = true,
    ShortFailureThreshold = 5,
    ShortWindowMinutes = 15,
    ShortLockMinutes = 30,
    LongFailureThreshold = 10,
    LongWindowMinutes = 60,
    LongLockMinutes = 1440,
  };

  private void StubCounts(int longCount, int shortCount)
  {
    // Diferencia as duas chamadas (mesma acao/email) pelo instante "since":
    // janela longa olha mais para tras (< now-30min), a curta mais recente.
    _repo.CountByActionAndTargetEmailAsync(AuditAction.LoginFailed, Normalized,
        Arg.Is<DateTime>(d => d < DateTime.UtcNow.AddMinutes(-30)), Arg.Any<CancellationToken>())
      .Returns(longCount);
    _repo.CountByActionAndTargetEmailAsync(AuditAction.LoginFailed, Normalized,
        Arg.Is<DateTime>(d => d >= DateTime.UtcNow.AddMinutes(-30)), Arg.Any<CancellationToken>())
      .Returns(shortCount);
  }

  [Fact]
  public async Task Evaluate_WhenDisabled_ReturnsNotLockedAndDoesNotCount()
  {
    var options = Thresholds();
    options.Enabled = false;

    var status = await Build(options).EvaluateAfterFailureAsync(Email, "u1");

    Assert.False(status.IsLocked);
    await _repo.DidNotReceive().CountByActionAndTargetEmailAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task Evaluate_WhenEmailBlank_ReturnsNotLocked(string email)
  {
    Assert.False((await Build(Thresholds()).EvaluateAfterFailureAsync(email, "u1")).IsLocked);
  }

  [Fact]
  public async Task Evaluate_WhenLongThresholdReached_LocksLongAndRecords()
  {
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountUnlocked, Normalized, Arg.Any<CancellationToken>())
      .Returns((AuditLog?)null);
    StubCounts(longCount: 10, shortCount: 0);

    var status = await Build(Thresholds()).EvaluateAfterFailureAsync(Email, "u1");

    Assert.True(status.IsLocked);
    Assert.Equal("long_window_threshold_exceeded", status.Reason);
    await _audit.Received(1).RecordAsync(
      AuditAction.AccountLocked, "system", "system", "u1", Normalized,
      Arg.Is<IReadOnlyDictionary<string, string>>(d =>
        d["reason"] == "long_window_threshold_exceeded" && d["failure_count"] == "10"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Evaluate_WhenOnlyShortThresholdReached_LocksShort()
  {
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountUnlocked, Normalized, Arg.Any<CancellationToken>())
      .Returns((AuditLog?)null);
    StubCounts(longCount: 9, shortCount: 5);

    var status = await Build(Thresholds()).EvaluateAfterFailureAsync(Email, "u1");

    Assert.True(status.IsLocked);
    Assert.Equal("short_window_threshold_exceeded", status.Reason);
    await _audit.Received(1).RecordAsync(
      AuditAction.AccountLocked, "system", "system", "u1", Normalized,
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d["reason"] == "short_window_threshold_exceeded"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Evaluate_WhenBelowBothThresholds_ReturnsNotLockedAndDoesNotRecord()
  {
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountUnlocked, Normalized, Arg.Any<CancellationToken>())
      .Returns((AuditLog?)null);
    StubCounts(longCount: 9, shortCount: 4);

    var status = await Build(Thresholds()).EvaluateAfterFailureAsync(Email, "u1");

    Assert.False(status.IsLocked);
    await _audit.DidNotReceive().RecordAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Evaluate_WhenRecentUnlock_NarrowsWindowToUnlockInstant()
  {
    var now = DateTime.UtcNow;
    var recentUnlock = now.AddMinutes(-5);
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountUnlocked, Normalized, Arg.Any<CancellationToken>())
      .Returns(Unlock(recentUnlock));

    var captured = new List<DateTime>();
    _repo.CountByActionAndTargetEmailAsync(AuditAction.LoginFailed, Normalized, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
      .Returns(ci => { captured.Add(ci.ArgAt<DateTime>(2)); return 0; });

    await Build(Thresholds()).EvaluateAfterFailureAsync(Email, "u1");

    // Unlock recente (now-5) e mais novo que ambos os windowStart (now-60 / now-15),
    // portanto as duas contagens partem do instante do unlock.
    Assert.All(captured, since => Assert.True(since >= recentUnlock.AddSeconds(-1)));
  }

  [Fact]
  public async Task Evaluate_WhenOldUnlock_UsesFullWindow()
  {
    var now = DateTime.UtcNow;
    _repo.GetLatestByActionAndTargetEmailAsync(AuditAction.AccountUnlocked, Normalized, Arg.Any<CancellationToken>())
      .Returns(Unlock(now.AddMinutes(-120)));

    var captured = new List<DateTime>();
    _repo.CountByActionAndTargetEmailAsync(AuditAction.LoginFailed, Normalized, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
      .Returns(ci => { captured.Add(ci.ArgAt<DateTime>(2)); return 0; });

    await Build(Thresholds()).EvaluateAfterFailureAsync(Email, "u1");

    // Unlock antigo (now-120) e anterior aos windowStart, entao usa a janela cheia.
    Assert.Contains(captured, since => since < now.AddMinutes(-50));
  }

  // ---- UnlockAsync ---------------------------------------------------------

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task Unlock_WhenTargetEmailBlank_Throws(string? email)
  {
    await Assert.ThrowsAsync<ArgumentException>(() =>
      Build().UnlockAsync(email!, "targetUser", "actorUser", "actor@x"));
  }

  [Fact]
  public async Task Unlock_RecordsAccountUnlockedAuditWithNormalizedEmail()
  {
    await Build().UnlockAsync(Email, "targetUser", "actorUser", "actor@x");

    await _audit.Received(1).RecordAsync(
      AuditAction.AccountUnlocked, "actorUser", "actor@x", "targetUser", Normalized,
      Arg.Is<IReadOnlyDictionary<string, string>>(d => d.ContainsKey("unlocked_at")),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Unlock_WhenTargetUserIdBlank_PassesNullTargetUser()
  {
    await Build().UnlockAsync(Email, "  ", "actorUser", "actor@x");

    await _audit.Received(1).RecordAsync(
      AuditAction.AccountUnlocked, "actorUser", "actor@x", null, Normalized,
      Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>());
  }
}
