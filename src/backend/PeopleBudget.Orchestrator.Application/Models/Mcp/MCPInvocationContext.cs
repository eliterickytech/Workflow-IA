using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

public record MCPInvocationContext(
  UserId? UserId = null,
  Guid? ExecutionId = null,
  string? AgentName = null,
  int? StepOrder = null,
  string InvocationSource = "manual",
  bool AllowWrite = false,
  int Iteration = 0,
  IReadOnlyCollection<string>? AllowedTools = null,
  IReadOnlyCollection<string>? AllowedServers = null,
  Guid? ProjectId = null);

public record MCPToolCallRequest(
  string ToolName,
  Dictionary<string, object> Parameters);

public record MCPToolResult(
  bool Success,
  string Output,
  string? Error = null,
  string? ServerName = null,
  string? ToolName = null,
  string AccessMode = "read",
  DateTime? StartedAt = null,
  DateTime? CompletedAt = null,
  string? AuthenticationSource = null,
  string? InvocationSource = null);

public static class MCPToolAccessModeResolver
{
  public static string Resolve(string? skillName, string? toolName)
  {
    var normalized = $"{skillName} {toolName}".ToLowerInvariant();

    return normalized.Contains("create", StringComparison.Ordinal) ||
           normalized.Contains("update", StringComparison.Ordinal) ||
           normalized.Contains("delete", StringComparison.Ordinal) ||
           normalized.Contains("write", StringComparison.Ordinal) ||
           normalized.Contains("commit", StringComparison.Ordinal) ||
           normalized.Contains("merge", StringComparison.Ordinal) ||
           normalized.Contains("approve", StringComparison.Ordinal) ||
           normalized.Contains("push", StringComparison.Ordinal) ||
           normalized.Contains("publish", StringComparison.Ordinal)
      ? "write"
      : "read";
  }
}
