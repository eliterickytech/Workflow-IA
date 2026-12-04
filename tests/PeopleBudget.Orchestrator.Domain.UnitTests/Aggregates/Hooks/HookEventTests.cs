using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Hooks;

// RIC-51/HOOKS-2: aggregate HookEvent (telemetria de hooks, colecao hook_events).
public class HookEventTests
{
  [Fact]
  public void Create_NormalizesStatus_TrimAndLowercase()
  {
    var sut = HookEvent.Create("file_scope_guard", "  BLOCK  ", null, null, null, null, null, null, null);

    Assert.Equal("block", sut.Status);
    Assert.Equal("file_scope_guard", sut.HookName);
  }

  [Fact]
  public void Create_TrimsHookName()
  {
    var sut = HookEvent.Create("  secret_scan  ", "warn", null, null, null, null, null, null, null);

    Assert.Equal("secret_scan", sut.HookName);
  }

  [Fact]
  public void Create_TruncatesOutputAndError_To2000()
  {
    var sut = HookEvent.Create("h", "ok", new string('x', 2500), new string('e', 3000),
      null, null, null, null, null);

    Assert.Equal(2000, sut.Output!.Length);
    Assert.Equal(2000, sut.Error!.Length);
  }

  [Fact]
  public void Create_ComputesDurationMs_FromInterval()
  {
    var started = new DateTime(2026, 7, 13, 10, 0, 0, DateTimeKind.Utc);
    var completed = started.AddMilliseconds(150);

    var sut = HookEvent.Create("h", "ok", null, null, started, completed, null, null, null);

    Assert.Equal(150, sut.DurationMs);
  }

  [Fact]
  public void Create_ClampsNegativeDuration_ToZero()
  {
    var started = new DateTime(2026, 7, 13, 10, 0, 0, DateTimeKind.Utc);
    var completed = started.AddMilliseconds(-500); // completed antes de started

    var sut = HookEvent.Create("h", "ok", null, null, started, completed, null, null, null);

    Assert.Equal(0, sut.DurationMs);
  }

  [Fact]
  public void Create_BlankOptionalRefs_BecomeNull()
  {
    var sut = HookEvent.Create("h", "ok", "", "", null, null, "  ", " ", "");

    Assert.Null(sut.Output);
    Assert.Null(sut.Error);
    Assert.Null(sut.ExecutionId);
    Assert.Null(sut.SessionId);
    Assert.Null(sut.ActorUserId);
  }

  [Fact]
  public void Create_TrimsAndKeepsExecutionSessionActor_WhenProvided()
  {
    var sut = HookEvent.Create("h", "ok", null, null, null, null, " exec-1 ", " sess-1 ", " user-1 ");

    Assert.Equal("exec-1", sut.ExecutionId);
    Assert.Equal("sess-1", sut.SessionId);
    Assert.Equal("user-1", sut.ActorUserId);
  }

  [Fact]
  public void Create_SetsCreatedAt_AndNonEmptyId()
  {
    var sut = HookEvent.Create("h", "ok", null, null, null, null, null, null, null);

    Assert.NotEqual(default, sut.CreatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id);
  }
}
