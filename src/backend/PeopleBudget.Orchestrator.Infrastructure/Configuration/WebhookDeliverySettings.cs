namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

public class WebhookDeliverySettings
{
  public const string SectionName = "WebhookDelivery";

  public int TimeoutSeconds { get; set; } = 30;
  public int MaxAttempts { get; set; } = 3;
  public int BaseDelayMilliseconds { get; set; } = 750;
}
