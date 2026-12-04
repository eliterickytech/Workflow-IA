namespace PeopleBudget.Orchestrator.Application.Models.Execution;

public sealed record ExecutionProgressPhase(string Name, DateTime StartedAt, DateTime? EndedAt);

public sealed record CliExecutionTelemetry(string Tool, string Engine, string? RequestedModel,
  string Channel, string Executor, string? ExternalSessionId = null, decimal? Credits = null);

/// <summary>Somente metadados observados. Nao armazena prompts, comandos ou saida da CLI.</summary>
public sealed record ExecutionProgressSnapshot(
  string RunId, string ExecutionId, int StepOrder, string AgentName,
  DateTime StartedAt, DateTime UpdatedAt, DateTime? EndedAt, string Status,
  string Phase, DateTime? CliStartedAt, DateTime? FirstOutputAt, DateTime? LastOutputAt,
  int ToolCalls, string? CurrentAction, IReadOnlyList<ExecutionProgressPhase> Phases)
{
  public DateTime? FirstResponseAt { get; init; }
  public string? ActiveAgentName { get; init; }
  public int OmittedPhases { get; init; }
  public long Sequence { get; init; }
  public CliExecutionTelemetry? Cli { get; init; }
}
