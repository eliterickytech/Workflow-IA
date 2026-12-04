using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp;

internal static class McpTraceFormatter
{
  public static string BuildTraceOutput(MCPToolResult result)
  {
    var lines = new List<string>
    {
      $"Source: {result.InvocationSource ?? "unknown"}",
      $"Auth: {result.AuthenticationSource ?? "none"}",
      $"Server: {result.ServerName ?? "unknown"}",
      $"Tool: {result.ToolName ?? "unknown"}",
      $"Access: {result.AccessMode}"
    };

    if (!string.IsNullOrWhiteSpace(result.Output))
      lines.Add($"Output: {Truncate(result.Output, 1200)}");

    return string.Join(Environment.NewLine, lines);
  }

  public static void RegisterInvocations(
    WorkflowExecution execution,
    IReadOnlyCollection<MCPToolResult>? invocations,
    string actionPrefix)
  {
    if (invocations is null || invocations.Count == 0)
      return;

    foreach (var invocation in invocations)
    {
      execution.AddActionResult(
        $"mcp.{actionPrefix}.{invocation.AccessMode}",
        $"{invocation.ServerName ?? "unknown"}/{invocation.ToolName ?? "unknown"}",
        invocation.Success ? "Success" : "Failed",
        BuildTraceOutput(invocation),
        invocation.Error,
        invocation.StartedAt ?? DateTime.UtcNow,
        invocation.CompletedAt ?? DateTime.UtcNow);
    }
  }

  /// <summary>Bloco de resultados de tools que o loop anexa como NOVA mensagem
  /// de user (RIC-61 I7 — antes o contexto inteiro era re-composto com o bloco
  /// concatenado no activityContext).</summary>
  public static string BuildToolResultsMessage(
    IReadOnlyList<MCPToolResult> results,
    int iteration)
  {
    var blocks = results.Select(result => $"""
      Tool: {result.ToolName}
      Server: {result.ServerName}
      Access: {result.AccessMode}
      AuthSource: {result.AuthenticationSource}
      Output:
      {Truncate(result.Output, 2400)}
      """);

    return $"""
      === MCP TOOL RESULTS (Iteration {iteration}) ===
      {string.Join("\n---\n", blocks)}
      """;
  }

  public static string Truncate(string value, int maxChars)
  {
    if (string.IsNullOrWhiteSpace(value) || value.Length <= maxChars)
      return value;

    return $"{value[..Math.Max(0, maxChars - 3)]}...";
  }
}
