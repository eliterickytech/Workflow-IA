namespace PeopleBudget.Orchestrator.Application.DTOs;

public record WebhookDeliveryReportDto(
  int TotalDeliveries,
  int Delivered,
  int Failed,
  decimal AverageAttempts,
  List<WebhookDeliveryByStatusDto> ByStatus,
  List<WebhookDeliveryByEndpointDto> ByEndpoint,
  List<WebhookDeliveryFailureDto> RecentFailures);

public record WebhookDeliveryByStatusDto(
  string Status,
  int Count);

public record WebhookDeliveryByEndpointDto(
  string WebhookUrl,
  int Deliveries,
  int Delivered,
  int Failed,
  decimal AverageAttempts,
  DateTime? LastAttemptAt);

public record WebhookDeliveryFailureDto(
  string ExecutionId,
  string WorkflowId,
  string Activity,
  string WebhookUrl,
  int TotalAttempts,
  int? LastStatusCode,
  string? LastError,
  DateTime? LastAttemptAt,
  List<string> Projects);
