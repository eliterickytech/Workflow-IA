namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Vinculo duravel sem credenciais. O estado local da CLI continua pertencendo ao executor.</summary>
public sealed record CliDurableSession
{
  public Guid Id { get; init; }
  public Guid ConversationId { get; init; }
  public string Binding { get; init; } = "";
  public string Channel { get; init; } = "Local";
  public string Executor { get; init; } = "";
  public string Repository { get; init; } = "";
  public Guid? UserId { get; init; }
  public Guid? ProjectId { get; init; }
  public string? ExternalSessionId { get; init; }
  public string? ContextFingerprint { get; init; }
  public string[] DeliveredParts { get; init; } = [];
  public string Status { get; init; } = "Idle";
  public string? Operation { get; init; }
  public CliExecutionTransfer? Transfer { get; init; }
  public CliRunResult? Result { get; init; }
  public long Revision { get; init; }
  public DateTime UpdatedAt { get; init; }
}
