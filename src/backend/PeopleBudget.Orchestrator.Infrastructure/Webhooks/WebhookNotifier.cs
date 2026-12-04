using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Webhooks;

public interface IWebhookNotifier
{
  Task<bool> NotifyAsync(string webhookUrl, object payload, CancellationToken ct = default);
}

public class WebhookNotifier : IWebhookNotifier
{
  private readonly HttpClient _httpClient;
  private readonly WebhookDeliverySettings _settings;
  private readonly ILogger<WebhookNotifier> _logger;

  public WebhookNotifier(
    HttpClient httpClient,
    IOptions<WebhookDeliverySettings> settings,
    ILogger<WebhookNotifier> logger)
  {
    _httpClient = httpClient;
    _settings = settings.Value;
    _logger = logger;
  }

  public async Task<bool> NotifyAsync(string webhookUrl, object payload, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(webhookUrl))
      return false;

    _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(1, _settings.TimeoutSeconds));

    try
    {
      using var response = await _httpClient.PostAsJsonAsync(webhookUrl, payload, ct);
      return response.IsSuccessStatusCode;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Webhook delivery failed for {WebhookUrl}", webhookUrl);
      return false;
    }
  }
}
