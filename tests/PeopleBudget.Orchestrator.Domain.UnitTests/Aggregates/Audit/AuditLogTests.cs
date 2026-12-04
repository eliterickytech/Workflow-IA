using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Audit;

public class AuditLogTests
{
  [Fact]
  public void Create_SetsFieldsTrimsAndNormalizesEmails()
  {
    var sut = AuditLog.Create(
      "  user_created  ",
      "  actor-1  ",
      "  Admin@TOTVS.com  ",
      targetUserId: "  target-1  ",
      targetEmail: "  Target@X.COM  ",
      ipAddress: "  1.2.3.4  ",
      userAgent: "  Mozilla  ");

    Assert.Equal("user_created", sut.Action);
    Assert.Equal("actor-1", sut.ActorUserId);
    Assert.Equal("admin@totvs.com", sut.ActorEmail);
    Assert.Equal("target-1", sut.TargetUserId);
    Assert.Equal("target@x.com", sut.TargetEmail);
    Assert.Equal("1.2.3.4", sut.IpAddress);
    Assert.Equal("Mozilla", sut.UserAgent);
    Assert.NotEqual(default, sut.Timestamp);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Empty(sut.Details);
  }

  [Fact]
  public void Create_WithoutOptionalFields_LeavesThemNull()
  {
    var sut = AuditLog.Create("login_success", "actor-1", "a@b.com");

    Assert.Null(sut.TargetUserId);
    Assert.Null(sut.TargetEmail);
    Assert.Null(sut.IpAddress);
    Assert.Null(sut.UserAgent);
    Assert.Empty(sut.Details);
  }

  [Fact]
  public void Create_WithWhitespaceOptionalFields_NormalizesToNull()
  {
    var sut = AuditLog.Create(
      "login_failed",
      "actor-1",
      "a@b.com",
      targetUserId: "   ",
      targetEmail: "   ",
      ipAddress: "   ",
      userAgent: "   ");

    Assert.Null(sut.TargetUserId);
    Assert.Null(sut.TargetEmail);
    Assert.Null(sut.IpAddress);
    Assert.Null(sut.UserAgent);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Create_WithBlankAction_Throws(string? action)
    => Assert.Throws<ArgumentException>(() => AuditLog.Create(action!, "actor-1", "a@b.com"));

  [Fact]
  public void Create_WithBlankActorUserId_Throws()
    => Assert.Throws<ArgumentException>(() => AuditLog.Create("action", "   ", "a@b.com"));

  [Fact]
  public void Create_WithBlankActorEmail_Throws()
    => Assert.Throws<ArgumentException>(() => AuditLog.Create("action", "actor-1", "   "));

  [Fact]
  public void Create_SkipsSensitiveDetailKeys()
  {
    var details = new Dictionary<string, string>
    {
      ["reason"] = "policy",
      ["password"] = "x",
      ["Senha"] = "y",
      ["auth_token"] = "z",
      ["pwd_hash"] = "h",
      ["secret"] = "s",
      ["apikey"] = "a",
    };

    var sut = AuditLog.Create("password_policy_violation", "actor-1", "a@b.com", details: details);

    Assert.Single(sut.Details);
    Assert.True(sut.Details.ContainsKey("reason"));
    Assert.False(sut.Details.ContainsKey("password"));
    Assert.False(sut.Details.ContainsKey("auth_token"));
  }

  [Fact]
  public void Create_TrimsDetailKeysAndDropsEmptyKeys()
  {
    var details = new Dictionary<string, string>
    {
      [" reason "] = "ok",
      ["   "] = "dropped",
    };

    var sut = AuditLog.Create("user_updated", "actor-1", "a@b.com", details: details);

    Assert.Single(sut.Details);
    Assert.Equal("ok", sut.Details["reason"]);
  }

  [Fact]
  public void Create_WithNullDetailValue_StoresEmptyString()
  {
    var details = new Dictionary<string, string> { ["note"] = null! };

    var sut = AuditLog.Create("user_updated", "actor-1", "a@b.com", details: details);

    Assert.Equal(string.Empty, sut.Details["note"]);
  }

  [Fact]
  public void Create_CopiesDetailsIntoNewDictionary()
  {
    var details = new Dictionary<string, string> { ["reason"] = "ok" };

    var sut = AuditLog.Create("user_updated", "actor-1", "a@b.com", details: details);

    Assert.NotSame(details, sut.Details);
  }

  [Fact]
  public void AuditAction_ConstantsHaveExpectedValues()
  {
    Assert.Equal("user_created", AuditAction.UserCreated);
    Assert.Equal("login_failed", AuditAction.LoginFailed);
    Assert.Equal("workflow_activity_started", AuditAction.WorkflowActivityStarted);
  }
}
