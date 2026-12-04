using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
namespace PeopleBudget.Orchestrator.Application.Models.Execution;

public record RepositoryCommandResult(
  string ActionType,
  string Target,
  string Status,
  string? Output,
  string? Error,
  DateTime StartedAt,
  DateTime? CompletedAt);
