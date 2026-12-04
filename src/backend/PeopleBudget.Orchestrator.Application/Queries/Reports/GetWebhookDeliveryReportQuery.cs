using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Reports;

public record GetWebhookDeliveryReportQuery(
  DateTime? From,
  DateTime? To,
  string? ExecutionId = null,
  string? WorkflowId = null,
  string? Status = null,
  string? Project = null) : IRequest<WebhookDeliveryReportDto>;

public class GetWebhookDeliveryReportQueryHandler
  : IRequestHandler<GetWebhookDeliveryReportQuery, WebhookDeliveryReportDto>
{
  private readonly IWebhookDeliveryHistoryRepository _repository;

  public GetWebhookDeliveryReportQueryHandler(IWebhookDeliveryHistoryRepository repository)
  {
    _repository = repository;
  }

  public async Task<WebhookDeliveryReportDto> Handle(GetWebhookDeliveryReportQuery request, CancellationToken ct)
  {
    var deliveries = await _repository.QueryAsync(
      request.From,
      request.To,
      request.ExecutionId,
      request.WorkflowId,
      request.Status,
      request.Project,
      ct);

    var byStatus = deliveries
      .GroupBy(delivery => delivery.Status)
      .Select(group => new WebhookDeliveryByStatusDto(group.Key, group.Count()))
      .OrderByDescending(item => item.Count)
      .ToList();

    var byEndpoint = deliveries
      .GroupBy(delivery => delivery.WebhookUrl)
      .Select(group => new WebhookDeliveryByEndpointDto(
        group.Key,
        group.Count(),
        group.Count(item => string.Equals(item.Status, "Delivered", StringComparison.OrdinalIgnoreCase)),
        group.Count(item => string.Equals(item.Status, "Failed", StringComparison.OrdinalIgnoreCase)),
        group.Count() == 0 ? 0 : Math.Round((decimal)group.Sum(item => item.TotalAttempts) / group.Count(), 2),
        group.Max(item => item.LastAttemptAt)))
      .OrderByDescending(item => item.Deliveries)
      .ToList();

    var recentFailures = deliveries
      .Where(delivery => string.Equals(delivery.Status, "Failed", StringComparison.OrdinalIgnoreCase))
      .OrderByDescending(delivery => delivery.LastAttemptAt ?? delivery.CreatedAt)
      .Take(10)
      .Select(delivery => new WebhookDeliveryFailureDto(
        delivery.ExecutionId,
        delivery.WorkflowId,
        delivery.Activity,
        delivery.WebhookUrl,
        delivery.TotalAttempts,
        delivery.LastStatusCode,
        delivery.LastError,
        delivery.LastAttemptAt,
        delivery.Projects.ToList()))
      .ToList();

    return new WebhookDeliveryReportDto(
      deliveries.Count,
      deliveries.Count(delivery => string.Equals(delivery.Status, "Delivered", StringComparison.OrdinalIgnoreCase)),
      deliveries.Count(delivery => string.Equals(delivery.Status, "Failed", StringComparison.OrdinalIgnoreCase)),
      deliveries.Count == 0 ? 0 : Math.Round((decimal)deliveries.Sum(delivery => delivery.TotalAttempts) / deliveries.Count, 2),
      byStatus,
      byEndpoint,
      recentFailures);
  }
}
