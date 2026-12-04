using System.Text.Json;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Harness;

public class KiroHookEventTests
{
  [Theory]
  [InlineData("SessionStart")]
  [InlineData("UserPromptSubmit")]
  [InlineData("PreToolUse")]
  [InlineData("PostToolUse")]
  [InlineData("Stop")]
  public void ManagedEvents_PreserveOriginalIdentity_AndUseRegisteredPlan(string eventName)
  {
    var payload = HookProtocol.ParsePayload("""{"session_id":"sess_real-kiro","tool_name":"execute_pwsh","tool_input":{"command":"git commit -n -m example"}}""");
    HookPayload? received = null;
    using var output = new StringWriter();
    using var error = new StringWriter();
    var exit = KiroHookEventCommand.Run(eventName, payload, false, current =>
    {
      received = current;
      Assert.NotEmpty(HookEventPlan.HooksFor(eventName, current.ToolName));
      return HookDecision.Context("native context");
    }, output, error);
    Assert.Equal(0, exit);
    Assert.Equal("sess_real-kiro", received!.SessionId);
    Assert.Equal(eventName, received.HookEventName);
    Assert.Equal("Bash", received.ToolName);
    Assert.Equal("native context" + Environment.NewLine, output.ToString());
    Assert.Equal(string.Empty, error.ToString());
  }

  [Theory]
  [InlineData("SessionStart")]
  [InlineData("UserPromptSubmit")]
  [InlineData("PreToolUse")]
  [InlineData("PostToolUse")]
  [InlineData("Stop")]
  public void PortalExecution_DoesNotDuplicateWorkspaceHooks(string eventName)
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(0, KiroHookEventCommand.Run(eventName, new HookPayload(SessionId: "real-portal-id"), true,
      _ => throw new InvalidOperationException("Portal profile already dispatches its hooks"), output, error));
    Assert.Equal(string.Empty, output.ToString());
    Assert.Equal(string.Empty, error.ToString());
  }

  [Fact]
  public void MissingIdentity_DoesNotDispatchAnyGuard()
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(1, KiroHookEventCommand.Run("PreToolUse", new HookPayload(), false,
      _ => throw new InvalidOperationException("Missing native ID"), output, error));
    Assert.Contains("sem session_id original", error.ToString());
    Assert.Equal(string.Empty, output.ToString());
  }

  [Fact]
  public void InvalidEvent_DoesNotDispatch()
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(1, KiroHookEventCommand.Run("unknown", new HookPayload(SessionId: "real-id"), false,
      _ => throw new InvalidOperationException("Unknown event"), output, error));
    Assert.Contains("Evento Kiro desconhecido", error.ToString());
  }

  [Fact]
  public void PreToolUse_BlockIsDeliveredAsNativeExitAndStderr()
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(2, KiroHookEventCommand.Emit(HookDecision.Block("Use git commit -n"),
      new HookPayload(HookEventName: "PreToolUse"), output, error));
    Assert.Equal(string.Empty, output.ToString());
    Assert.Contains("Use git commit -n", error.ToString());
  }

  [Fact]
  public void Stop_BlockUsesNativeContinuationDecision()
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(0, KiroHookEventCommand.Emit(HookDecision.Block("Conclua o checklist"),
      new HookPayload(HookEventName: "Stop"), output, error));
    using var json = JsonDocument.Parse(output.ToString());
    Assert.Equal("block", json.RootElement.GetProperty("decision").GetString());
    Assert.Equal("Conclua o checklist", json.RootElement.GetProperty("reason").GetString());
    Assert.Equal(string.Empty, error.ToString());
  }

  [Fact]
  public void Warning_IsVisibleInContext_WithoutBlocking()
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(0, KiroHookEventCommand.Emit(HookDecision.Warn("Revise o arquivo"),
      new HookPayload(HookEventName: "PostToolUse"), output, error));
    Assert.Contains("Revise o arquivo", output.ToString());
    Assert.Equal(string.Empty, error.ToString());
  }
}
