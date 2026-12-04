namespace PeopleBudget.Orchestrator.Application.DTOs;

public record EstimationRuleDto(
  string Unit,
  decimal HoursPerPoint,
  decimal DaysPerPoint,
  DateTime UpdatedAt,
  string? UpdatedBy);

public record UpdateEstimationRuleRequest(
  string? Unit = null,
  decimal? HoursPerPoint = null,
  decimal? DaysPerPoint = null);
