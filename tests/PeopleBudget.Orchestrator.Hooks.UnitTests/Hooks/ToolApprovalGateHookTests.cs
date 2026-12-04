using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

public class ToolApprovalGateHookTests
{
  private readonly IToolApprovalClient _client = Substitute.For<IToolApprovalClient>();

  private ToolApprovalGateHook Hook() => new(_client);

  private static HookPayload BashPayload()
    => new(ToolName: "Bash", SessionId: Guid.NewGuid().ToString(), Cwd: "C:/x",
      HookEventName: "PreToolUse", ToolInputJson: """{"command":"git push"}""");

  [Fact]
  public void Allowed_Outcome_ReturnsAllow()
  {
    _client.Decide(Arg.Any<ToolApprovalQuery>()).Returns(new ToolApprovalOutcome(true, "ok"));

    var decision = Hook().Execute(BashPayload());

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void Denied_Outcome_ReturnsBlock_WithReason()
  {
    _client.Decide(Arg.Any<ToolApprovalQuery>()).Returns(new ToolApprovalOutcome(false, "human denied"));

    var decision = Hook().Execute(BashPayload());

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Equal("human denied", decision.Message);
  }

  [Fact]
  public void NoToolName_SkipsGate_ReturnsAllow()
  {
    var decision = Hook().Execute(new HookPayload(HookEventName: "PreToolUse"));

    Assert.Equal(EHookAction.Allow, decision.Action);
    _client.DidNotReceive().Decide(Arg.Any<ToolApprovalQuery>());
  }

  [Fact]
  public void ClientThrows_FailsClosed_ReturnsBlock()
  {
    _client.Decide(Arg.Any<ToolApprovalQuery>()).Returns(_ => throw new InvalidOperationException("boom"));

    var decision = Hook().Execute(BashPayload());

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("fail-closed", decision.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public void PassesNormalizedQuery_ToClient()
  {
    ToolApprovalQuery? captured = null;
    _client.Decide(Arg.Do<ToolApprovalQuery>(q => captured = q)).Returns(new ToolApprovalOutcome(true, null));

    Hook().Execute(BashPayload());

    Assert.NotNull(captured);
    Assert.Equal("Bash", captured!.ToolName);
    Assert.Contains("git push", captured.ToolInputJson);
  }
}
