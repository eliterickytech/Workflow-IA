using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Webhook;

public class WebhookDeliveryHistory : AggregateRoot<Guid>
{
  public string ExecutionId { get; private set; } = default!;
  public string WorkflowId { get; private set; } = default!;
  public string Activity { get; private set; } = default!;
  public string WebhookUrl { get; private set; } = default!;
  public string Status { get; private set; } = "Pending";

  private List<string> _projects = new();
  public IReadOnlyCollection<string> Projects => _projects.AsReadOnly();

  private List<WebhookDeliveryAttempt> _attempts = new();
  public IReadOnlyCollection<WebhookDeliveryAttempt> Attempts => _attempts.AsReadOnly();

  public int TotalAttempts { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime? FirstAttemptAt { get; private set; }
  public DateTime? LastAttemptAt { get; private set; }
  public int? LastStatusCode { get; private set; }
  public string? LastError { get; private set; }
  public string? LastResponseBody { get; private set; }

  private WebhookDeliveryHistory() { }

  public static WebhookDeliveryHistory Create(
    string executionId,
    string workflowId,
    string activity,
    string webhookUrl,
    IReadOnlyCollection<string> projects)
  {
    var history = new WebhookDeliveryHistory
    {
      Id = Guid.NewGuid(),
      ExecutionId = executionId,
      WorkflowId = workflowId,
      Activity = activity,
      WebhookUrl = webhookUrl,
      Status = "Pending",
      CreatedAt = DateTime.UtcNow
    };

    history._projects.AddRange(projects
      .Where(project => !string.IsNullOrWhiteSpace(project))
      .Select(project => project.Trim().ToLowerInvariant())
      .Distinct(StringComparer.OrdinalIgnoreCase));

    return history;
  }

  public void RegisterAttempt(
    int attemptNumber,
    bool success,
    int? statusCode,
    string? error,
    string? responseBody,
    DateTime startedAt,
    DateTime completedAt)
  {
    _attempts.Add(new WebhookDeliveryAttempt(
      Guid.NewGuid(),
      attemptNumber,
      success,
      statusCode,
      error,
      responseBody,
      startedAt,
      completedAt));

    TotalAttempts = _attempts.Count;
    FirstAttemptAt ??= startedAt;
    LastAttemptAt = completedAt;
    LastStatusCode = statusCode;
    LastError = error;
    LastResponseBody = responseBody;
    Status = success ? "Delivered" : "Failed";
  }
}

public record WebhookDeliveryAttempt(
  Guid AttemptId,
  int AttemptNumber,
  bool Success,
  int? StatusCode,
  string? Error,
  string? ResponseBody,
  DateTime StartedAt,
  DateTime CompletedAt);
