using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public record WorkspaceToolContext(ExecutionWorkspaceInfo Workspace, string AgentName, string Activity,
  UserId? UserId, Guid? ExecutionId);

public record WorkspaceToolCall(string Operation, string Root = "repository", string Path = ".",
  string? Content = null, string? ExpectedHash = null, string? Command = null, int TimeoutSeconds = 120);

public interface IWorkspaceToolRunner
{
  Task<MCPToolResult> InvokeAsync(WorkspaceToolContext context, WorkspaceToolCall call, CancellationToken ct);
}

public interface IWorkspaceToolGuard
{
  Task<string?> EnsureAllowedAsync(WorkspaceToolContext context, WorkspaceToolCall call, string path, string eventName, CancellationToken ct);
}
