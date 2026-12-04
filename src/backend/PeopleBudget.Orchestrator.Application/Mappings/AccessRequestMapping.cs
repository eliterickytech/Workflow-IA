using PeopleBudget.Orchestrator.Application.DTOs;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class AccessRequestMapping
{
  public static AccessRequestDto ToDto(this AccessRequestAggregate r, string? areaName)
    => new(
      r.Id.Value.ToString(),
      r.UserId?.Value.ToString(),
      r.Email,
      r.DisplayName,
      r.AreaId.Value.ToString(),
      areaName,
      r.Justification,
      r.Status.ToString(),
      r.DecidedBy?.ToString(),
      r.DecidedAt,
      r.DecisionReason,
      r.CreatedAt);
}
