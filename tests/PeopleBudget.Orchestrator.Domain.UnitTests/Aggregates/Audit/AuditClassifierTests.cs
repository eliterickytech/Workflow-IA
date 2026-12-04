using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Audit;

/// <summary>
/// Classificacao pura (categoria/resultado), redacao/truncamento de payload e os
/// novos campos de canal/payload no aggregate AuditLog (RIC-171).
/// </summary>
public class AuditClassifierTests
{
  [Theory]
  [InlineData("login_success", AuditCategory.Auth)]
  [InlineData("login_failed", AuditCategory.Auth)]
  [InlineData("user_updated", AuditCategory.Crud)]
  [InlineData("skill_created", AuditCategory.Crud)]
  [InlineData("workflow_step_ended", AuditCategory.Workflow)]
  [InlineData("cli.execution", AuditCategory.Workflow)]
  [InlineData("spec.published", AuditCategory.Publish)]
  [InlineData("sdd.approved", AuditCategory.Publish)]
  [InlineData("mcp.connected", AuditCategory.Config)]
  [InlineData("llm_provider_updated", AuditCategory.Config)]
  [InlineData("password_changed", AuditCategory.Security)]
  [InlineData("account_locked", AuditCategory.Security)]
  [InlineData("user_role_changed", AuditCategory.Security)]
  public void Categorize_MapsActionToCategory(string action, string expected)
    => Assert.Equal(expected, AuditClassifier.Categorize(action));

  [Theory]
  [InlineData(200, AuditResult.Success)]
  [InlineData(201, AuditResult.Success)]
  [InlineData(401, AuditResult.Denied)]
  [InlineData(403, AuditResult.Denied)]
  [InlineData(400, AuditResult.Failure)]
  [InlineData(500, AuditResult.Failure)]
  public void ResultFromStatus_MapsStatusToResult(int status, string expected)
    => Assert.Equal(expected, AuditClassifier.ResultFromStatus(status));

  [Theory]
  [InlineData("login_success", AuditResult.Success)]
  [InlineData("login_failed", AuditResult.Failure)]
  [InlineData("account_locked", AuditResult.Denied)]
  [InlineData("account_unlocked", AuditResult.Success)]
  [InlineData("password_policy_violation", AuditResult.Denied)]
  public void ResultFromAction_MapsActionToResult(string action, string expected)
    => Assert.Equal(expected, AuditClassifier.ResultFromAction(action));

  [Fact]
  public void Sanitize_RedactsBearerToken()
  {
    var redacted = AuditPayload.Sanitize("token is Bearer abc.def.ghi123 here");
    Assert.NotNull(redacted);
    Assert.DoesNotContain("abc.def.ghi123", redacted);
    Assert.Contains("***", redacted);
  }

  [Fact]
  public void Sanitize_RedactsSecretKeyValue()
  {
    var redacted = AuditPayload.Sanitize("{\"password\":\"s3cr3t\",\"name\":\"ana\"}");
    Assert.NotNull(redacted);
    Assert.DoesNotContain("s3cr3t", redacted);
    Assert.Contains("ana", redacted!);
  }

  [Fact]
  public void Sanitize_TruncatesLongPayload()
  {
    var big = new string('x', AuditPayload.MaxLength + 500);
    var sanitized = AuditPayload.Sanitize(big);
    Assert.NotNull(sanitized);
    Assert.True(sanitized!.Length <= AuditPayload.MaxLength + 20);
    Assert.EndsWith("[truncado]", sanitized);
  }

  [Fact]
  public void Sanitize_WhenEmpty_ReturnsNull()
    => Assert.Null(AuditPayload.Sanitize(""));

  [Fact]
  public void Create_SetsChannelCategoryResultAndSanitizedPayloads()
  {
    var log = AuditLog.Create(
      action: "cli.execution",
      actorUserId: "system",
      actorEmail: "system@orchestrator",
      channel: AuditChannel.Cli,
      category: AuditCategory.Workflow,
      result: AuditResult.Failure,
      prompt: "run tests",
      output: "token=abc123 done",
      error: "exit code 1");

    Assert.Equal(AuditChannel.Cli, log.Channel);
    Assert.Equal(AuditCategory.Workflow, log.Category);
    Assert.Equal(AuditResult.Failure, log.Result);
    Assert.Equal("run tests", log.Prompt);
    Assert.NotNull(log.Output);
    Assert.DoesNotContain("abc123", log.Output!);
    Assert.Equal("exit code 1", log.Error);
  }
}
