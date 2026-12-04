using PeopleBudget.Orchestrator.Domain.Aggregates.Webhook;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Webhook;

public class WebhookDeliveryHistoryTests
{
  private static WebhookDeliveryHistory NewHistory(IReadOnlyCollection<string>? projects = null)
    => WebhookDeliveryHistory.Create("exec-1", "wf-1", "DRH-1", "https://hook", projects ?? new[] { "proj" });

  [Fact]
  public void Create_SetsDefaults()
  {
    var sut = NewHistory();

    Assert.Equal("exec-1", sut.ExecutionId);
    Assert.Equal("wf-1", sut.WorkflowId);
    Assert.Equal("DRH-1", sut.Activity);
    Assert.Equal("https://hook", sut.WebhookUrl);
    Assert.Equal("Pending", sut.Status);
    Assert.Equal(0, sut.TotalAttempts);
    Assert.Empty(sut.Attempts);
    Assert.NotEqual(default, sut.CreatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Null(sut.FirstAttemptAt);
    Assert.Null(sut.LastAttemptAt);
  }

  [Fact]
  public void Create_NormalizesAndDedupesProjects()
  {
    var sut = NewHistory(new[] { "ProjA", "proja", "  ProjB  ", "", "   " });

    Assert.Equal(2, sut.Projects.Count);
    Assert.Contains("proja", sut.Projects);
    Assert.Contains("projb", sut.Projects);
  }

  [Fact]
  public void RegisterAttempt_Success_MarksDeliveredAndCapturesLastState()
  {
    var sut = NewHistory();
    var started = DateTime.UtcNow.AddSeconds(-2);
    var completed = DateTime.UtcNow;

    sut.RegisterAttempt(1, success: true, statusCode: 200, error: null, responseBody: "OK", started, completed);

    Assert.Equal(1, sut.TotalAttempts);
    Assert.Single(sut.Attempts);
    Assert.Equal(started, sut.FirstAttemptAt);
    Assert.Equal(completed, sut.LastAttemptAt);
    Assert.Equal(200, sut.LastStatusCode);
    Assert.Null(sut.LastError);
    Assert.Equal("OK", sut.LastResponseBody);
    Assert.Equal("Delivered", sut.Status);

    var attempt = sut.Attempts.First();
    Assert.NotEqual(Guid.Empty, attempt.AttemptId);
    Assert.Equal(1, attempt.AttemptNumber);
    Assert.True(attempt.Success);
    Assert.Equal(200, attempt.StatusCode);
    Assert.Null(attempt.Error);
    Assert.Equal("OK", attempt.ResponseBody);
    Assert.Equal(started, attempt.StartedAt);
    Assert.Equal(completed, attempt.CompletedAt);
  }

  [Fact]
  public void RegisterAttempt_Failure_MarksFailedAndCapturesError()
  {
    var sut = NewHistory();

    sut.RegisterAttempt(1, success: false, statusCode: 500, error: "boom", responseBody: null, DateTime.UtcNow, DateTime.UtcNow);

    Assert.Equal("Failed", sut.Status);
    Assert.Equal(500, sut.LastStatusCode);
    Assert.Equal("boom", sut.LastError);
  }

  [Fact]
  public void RegisterAttempt_MultipleAttempts_KeepsFirstTimestampAndAdvancesLast()
  {
    var sut = NewHistory();
    var firstStarted = DateTime.UtcNow.AddMinutes(-2);
    var secondCompleted = DateTime.UtcNow;

    sut.RegisterAttempt(1, false, 500, "e1", null, firstStarted, firstStarted.AddSeconds(1));
    sut.RegisterAttempt(2, true, 200, null, "OK", secondCompleted.AddSeconds(-1), secondCompleted);

    Assert.Equal(2, sut.TotalAttempts);
    Assert.Equal(firstStarted, sut.FirstAttemptAt);
    Assert.Equal(secondCompleted, sut.LastAttemptAt);
    Assert.Equal("Delivered", sut.Status);
  }
}
