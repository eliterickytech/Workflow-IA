using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class ExecutionGateMappings
{
  public static ExecutionGateDto ToDto(this ExecutionGate g) => new(
    g.Id.ToString(),
    g.ExecutionId.ToString(),
    g.ActivityId?.ToString(),
    g.GateName,
    g.Status.ToString(),
    g.Details,
    g.Verdict,
    g.Comment,
    g.RequestedAt,
    g.RequestedBy,
    g.DecidedAt,
    g.DecidedBy?.ToString(),
    g.StepOrder,
    g.ObservedDecidedAt,
    g.ClockSkewAdjusted, g.ApprovedCriterionIds);
}
