using System.Reflection;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Mcp;

// McpTraceFormatter e `internal static` (sem InternalsVisibleTo para este
// projeto). Invocamos os metodos publicos por reflection; o coverlet conta a
// cobertura pelo IL executado.
public class McpTraceFormatterTests
{
  private static readonly Type FormatterType =
    typeof(PeopleBudget.Orchestrator.AgentFramework.Mcp.ProvidedAgentTools).Assembly
      .GetType("PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp.McpTraceFormatter", throwOnError: true)!;

  private static string BuildTraceOutput(MCPToolResult result)
    => (string)Invoke("BuildTraceOutput", result)!;

  private static string Truncate(string value, int maxChars)
    => (string)Invoke("Truncate", value, maxChars)!;

  private static void RegisterInvocations(
    WorkflowExecution execution,
    IReadOnlyCollection<MCPToolResult>? invocations,
    string actionPrefix)
    => Invoke("RegisterInvocations", execution, invocations, actionPrefix);

  private static string BuildToolResultsMessage(
    IReadOnlyList<MCPToolResult> results,
    int iteration)
    => (string)Invoke("BuildToolResultsMessage", results, iteration)!;

  private static object? Invoke(string name, params object?[] args)
  {
    var method = FormatterType.GetMethod(name, BindingFlags.Public | BindingFlags.Static)!;
    return method.Invoke(null, args);
  }

  private static WorkflowExecution NewExecution()
    => WorkflowExecution.Start(WorkflowId.CreateNew(), "sprint", "activity", new List<string>());

  // ---------- BuildTraceOutput ----------

  [Fact]
  public void BuildTraceOutput_WithAllFields_RendersEveryLine()
  {
    var result = new MCPToolResult(
      true,
      "the output",
      Error: "err",
      ServerName: "jira",
      ToolName: "get_issue",
      AccessMode: "write",
      AuthenticationSource: "pat",
      InvocationSource: "agent-native-tool");

    var text = BuildTraceOutput(result);

    Assert.Contains("Source: agent-native-tool", text);
    Assert.Contains("Auth: pat", text);
    Assert.Contains("Server: jira", text);
    Assert.Contains("Tool: get_issue", text);
    Assert.Contains("Access: write", text);
    Assert.Contains("Output: the output", text);
  }

  [Fact]
  public void BuildTraceOutput_WithNulls_UsesDefaults_AndOmitsOutput()
  {
    var result = new MCPToolResult(false, "");

    var text = BuildTraceOutput(result);

    Assert.Contains("Source: unknown", text);
    Assert.Contains("Auth: none", text);
    Assert.Contains("Server: unknown", text);
    Assert.Contains("Tool: unknown", text);
    Assert.Contains("Access: read", text);
    Assert.DoesNotContain("Output:", text);
  }

  [Fact]
  public void BuildTraceOutput_LongOutput_IsTruncatedTo1200()
  {
    var result = new MCPToolResult(true, new string('x', 1300));

    var text = BuildTraceOutput(result);

    Assert.Contains("...", text);
    Assert.DoesNotContain(new string('x', 1201), text);
  }

  // ---------- Truncate ----------

  [Fact]
  public void Truncate_ShorterThanMax_ReturnsUnchanged()
  {
    Assert.Equal("short", Truncate("short", 100));
  }

  [Fact]
  public void Truncate_LengthEqualsMax_ReturnsUnchanged()
  {
    Assert.Equal("abcde", Truncate("abcde", 5));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Truncate_WhitespaceOrEmpty_ReturnsUnchanged(string value)
  {
    Assert.Equal(value, Truncate(value, 1));
  }

  [Fact]
  public void Truncate_Longer_AppendsEllipsis()
  {
    Assert.Equal("ab...", Truncate("abcdefghij", 5));
  }

  [Fact]
  public void Truncate_MaxSmallerThanEllipsis_ClampsToZero()
  {
    // max-3 fica negativo; Math.Max(0, ...) evita indice invalido.
    Assert.Equal("...", Truncate("abcdefghij", 2));
  }

  // ---------- RegisterInvocations ----------

  [Fact]
  public void RegisterInvocations_Null_DoesNothing()
  {
    var execution = NewExecution();

    RegisterInvocations(execution, null, "prompt-context");

    Assert.Empty(execution.Actions);
  }

  [Fact]
  public void RegisterInvocations_Empty_DoesNothing()
  {
    var execution = NewExecution();

    RegisterInvocations(execution, new List<MCPToolResult>(), "prompt-context");

    Assert.Empty(execution.Actions);
  }

  [Fact]
  public void RegisterInvocations_AddsOneActionPerInvocation()
  {
    var execution = NewExecution();
    var started = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var completed = started.AddSeconds(5);

    var ok = new MCPToolResult(
      true, "out1", ServerName: "jira", ToolName: "get_issue",
      AccessMode: "read", StartedAt: started, CompletedAt: completed);
    var failed = new MCPToolResult(
      false, "", Error: "boom", ServerName: null, ToolName: null, AccessMode: "write");

    RegisterInvocations(execution, new List<MCPToolResult> { ok, failed }, "agent-native-tool");

    Assert.Equal(2, execution.Actions.Count);

    var first = execution.Actions.First();
    Assert.Equal("mcp.agent-native-tool.read", first.ActionType);
    Assert.Equal("jira/get_issue", first.Target);
    Assert.Equal("Success", first.Status);
    Assert.Null(first.Error);
    Assert.Equal(started, first.StartedAt);
    Assert.Equal(completed, first.CompletedAt);
    Assert.Contains("Server: jira", first.Output);

    var second = execution.Actions.Last();
    Assert.Equal("mcp.agent-native-tool.write", second.ActionType);
    Assert.Equal("unknown/unknown", second.Target);
    Assert.Equal("Failed", second.Status);
    Assert.Equal("boom", second.Error);
  }

  // ---------- BuildToolResultsMessage ----------

  [Fact]
  public void BuildToolResultsMessage_SingleResult_RendersHeaderAndBlock()
  {
    var result = new MCPToolResult(
      true, "out-one", ServerName: "jira", ToolName: "get_issue",
      AccessMode: "read", AuthenticationSource: "pat");

    var text = BuildToolResultsMessage(new List<MCPToolResult> { result }, 3);

    // I7: o bloco vira uma NOVA mensagem de user — nao carrega mais o
    // activityContext concatenado.
    Assert.StartsWith("=== MCP TOOL RESULTS (Iteration 3) ===", text);
    Assert.Contains("Tool: get_issue", text);
    Assert.Contains("Server: jira", text);
    Assert.Contains("Access: read", text);
    Assert.Contains("AuthSource: pat", text);
    Assert.Contains("out-one", text);
  }

  [Fact]
  public void BuildToolResultsMessage_MultipleResults_AreSeparated()
  {
    var r1 = new MCPToolResult(true, "out-one", ServerName: "jira", ToolName: "get_issue");
    var r2 = new MCPToolResult(true, "out-two", ServerName: "db", ToolName: "find");

    var text = BuildToolResultsMessage(new List<MCPToolResult> { r1, r2 }, 1);

    Assert.Contains("---", text);
    Assert.Contains("out-one", text);
    Assert.Contains("out-two", text);
  }

  [Fact]
  public void BuildToolResultsMessage_LongOutput_IsTruncatedTo2400()
  {
    var result = new MCPToolResult(true, new string('y', 2500), ServerName: "s", ToolName: "t");

    var text = BuildToolResultsMessage(new List<MCPToolResult> { result }, 1);

    Assert.Contains("...", text);
    Assert.DoesNotContain(new string('y', 2401), text);
  }
}
