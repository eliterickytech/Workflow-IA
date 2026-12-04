namespace PeopleBudget.Orchestrator.Application.DTOs;

public record ExecutionGateDto(
  string Id,
  string ExecutionId,
  string? ActivityId,
  string GateName,
  string Status,
  string? Details,
  string? Verdict,
  string? Comment,
  DateTime RequestedAt,
  string? RequestedBy,
  DateTime? DecidedAt,
  string? DecidedBy,
  /// <summary>Ordem (decimal normalizada) do step que pediu o gate. Liga o gate
  /// ao card da timeline. Null em gates legados.</summary>
  int? StepOrder = null,
  DateTime? ObservedDecidedAt = null,
  bool ClockSkewAdjusted = false, IReadOnlyList<string>? ApprovedCriterionIds = null);

public record RequestExecutionGateRequest(
  string GateName,
  string? Details);

public record DecideExecutionGateRequest(
  string Verdict,
  string? Comment, IReadOnlyList<string>? ApprovedCriterionIds = null);
