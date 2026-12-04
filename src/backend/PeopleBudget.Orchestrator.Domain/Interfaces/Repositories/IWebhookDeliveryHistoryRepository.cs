using PeopleBudget.Orchestrator.Domain.Aggregates.Webhook;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IWebhookDeliveryHistoryRepository
{
  Task UpsertAsync(WebhookDeliveryHistory history, CancellationToken ct = default);

  Task<WebhookDeliveryHistory?> GetByExecutionIdAsync(
    string executionId,
    string webhookUrl,
    CancellationToken ct = default);

  Task<IReadOnlyList<WebhookDeliveryHistory>> QueryAsync(
    DateTime? from,
    DateTime? to,
    string? executionId = null,
    string? workflowId = null,
    string? status = null,
    string? project = null,
    CancellationToken ct = default);
}
