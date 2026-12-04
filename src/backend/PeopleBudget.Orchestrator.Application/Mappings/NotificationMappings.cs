using PeopleBudget.Orchestrator.Application.DTOs;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class NotificationMappings
{
  public static NotificationDto ToDto(this NotificationAggregate n) => new(
    n.Id.Value.ToString(),
    n.ProjectId.ToString(),
    n.UserId.ToString(),
    n.Title,
    n.Content,
    n.Category.ToString(),
    n.IsRead,
    n.CreatedAt,
    n.UpdatedAt,
    n.ActionRoute);
}
