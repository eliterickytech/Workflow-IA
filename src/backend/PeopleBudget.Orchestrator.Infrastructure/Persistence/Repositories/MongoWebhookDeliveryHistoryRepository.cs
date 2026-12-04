using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Webhook;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoWebhookDeliveryHistoryRepository : IWebhookDeliveryHistoryRepository
{
  private readonly IMongoCollection<WebhookDeliveryHistory> _collection;

  public MongoWebhookDeliveryHistoryRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<WebhookDeliveryHistory>("webhook_deliveries");
  }

  public async Task UpsertAsync(WebhookDeliveryHistory history, CancellationToken ct = default)
  {
    await _collection.ReplaceOneAsync(
      item => item.ExecutionId == history.ExecutionId && item.WebhookUrl == history.WebhookUrl,
      history,
      new ReplaceOptions { IsUpsert = true },
      ct);
  }

  public async Task<WebhookDeliveryHistory?> GetByExecutionIdAsync(
    string executionId,
    string webhookUrl,
    CancellationToken ct = default)
  {
    return await _collection
      .Find(item => item.ExecutionId == executionId && item.WebhookUrl == webhookUrl)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<WebhookDeliveryHistory>> QueryAsync(
    DateTime? from,
    DateTime? to,
    string? executionId = null,
    string? workflowId = null,
    string? status = null,
    string? project = null,
    CancellationToken ct = default)
  {
    var builder = Builders<WebhookDeliveryHistory>.Filter;
    var filter = builder.Empty;

    if (from.HasValue)
      filter &= builder.Gte(item => item.LastAttemptAt, from.Value);

    if (to.HasValue)
      filter &= builder.Lte(item => item.LastAttemptAt, to.Value);

    if (!string.IsNullOrWhiteSpace(executionId))
      filter &= builder.Eq(item => item.ExecutionId, executionId.Trim());

    if (!string.IsNullOrWhiteSpace(workflowId))
      filter &= builder.Eq(item => item.WorkflowId, workflowId.Trim());

    if (!string.IsNullOrWhiteSpace(status))
      filter &= builder.Eq(item => item.Status, status.Trim());

    if (!string.IsNullOrWhiteSpace(project))
      filter &= builder.AnyEq(item => item.Projects, project.Trim().ToLowerInvariant());

    return await _collection
      .Find(filter)
      .SortByDescending(item => item.LastAttemptAt)
      .ToListAsync(ct);
  }
}
