using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using System.Text.Json;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

public class KiroHookPayloadTests
{
  [Theory]
  [InlineData("git commit -m example", EHookAction.Block)]
  [InlineData("git commit -n -m example", EHookAction.Allow)]
  public void NativePowershellCommand_IsEvaluatedByNoVerifyRule(string command, EHookAction expected)
  {
    var payload = HookProtocol.ParsePayload(JsonSerializer.Serialize(new { tool_name = "execute_pwsh", tool_input = new { command } }));
    Assert.Equal(expected, CommitNoVerifyRule.Evaluate(payload.Command!).Action);
  }

  [Theory]
  [InlineData("src/mask.directive.ts", false)]
  [InlineData("Infrastructure/Repositories/ValueClassRepository.cs", true)]
  public void NativePowershellCommit_MongoReviewDependsOnDiff_NotAgentLabel(string file, bool expectedReview)
  {
    var state = Substitute.For<IExecutionState>();
    state.HasActiveExecution.Returns(true);
    state.ExecutionId.Returns("fixture-execution");
    state.ActiveAgent.Returns("FrontendSpecialist");
    var workspace = Substitute.For<IWorkspace>();
    workspace.ProjectRoot.Returns(Path.GetTempPath());
    var processes = Substitute.For<IProcessRunner>();
    processes.Run("git", Arg.Any<string>(), Arg.Any<string>(), 10).Returns(new ProcResult(0, "head", ""));
    processes.Run("git", "diff --cached --name-only -z --no-renames", Arg.Any<string>(), 10).Returns(new ProcResult(0, file + "\0", ""));
    processes.Run("git", "remote get-url origin", Arg.Any<string>(), 10).Returns(new ProcResult(0, "https://dev.azure.com/org/project/_git/worker.git", ""));
    var gate = Substitute.For<IMongoReviewGateClient>();
    gate.Check(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(new MongoReviewGateResult(true, "approved"));
    var payload = HookProtocol.ParsePayload(JsonSerializer.Serialize(new { tool_name = "execute_pwsh", cwd = Path.GetTempPath(), tool_input = new { command = "git commit -n -m fixture" } }));
    Assert.Equal(EHookAction.Allow, new MongoReviewGuardHook(state, workspace, processes, gate).Execute(payload).Action);
    if (expectedReview) gate.Received(1).Check("fixture-execution", "worker", Arg.Any<string>());
    else gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
  }

  [Fact]
  public void PowershellPayload_UsesExistingCommitAndMongoPolicies()
  {
    var payload = HookProtocol.ParsePayload("""{"session_id":"sess_test","hook_event_name":"PreToolUse","cwd":"workspace","tool_name":"execute_pwsh","tool_input":{"command":"git commit -n -m example","cwd":"workspace"}}""");
    Assert.Equal("Bash", payload.ToolName);
    Assert.Equal("git commit -n -m example", payload.Command);
    Assert.Equal("sess_test", payload.SessionId);
    var hooks = HookEventPlan.HooksFor("PreToolUse", payload.ToolName);
    Assert.Contains("commit_no_verify_enforcer", hooks);
    Assert.Contains("mongo_review_guard", hooks);
    Assert.Contains("file_scope_guard", hooks);
  }

  [Fact]
  public void WritePayload_ExtractsTextForCommentAndSecretChecks()
  {
    var payload = HookProtocol.ParsePayload("""{"hook_event_name":"PreToolUse","tool_name":"fs_write","tool_input":{"path":"src/component.ts","text":"const amount = 1;"}}""");
    Assert.Equal("Write", payload.ToolName);
    Assert.Equal("src/component.ts", payload.FilePath);
    Assert.Equal("const amount = 1;", payload.EditedText);
    Assert.Contains("no_inline_comments", HookEventPlan.HooksFor("PreToolUse", payload.ToolName));
    Assert.Contains("secret_scan", HookEventPlan.HooksFor("PostToolUse", payload.ToolName));
  }

  [Fact]
  public void McpPayload_StillPassesThroughGatewayPolicy()
  {
    var payload = HookProtocol.ParsePayload("""{"hook_event_name":"PreToolUse","tool_name":"mcp_peoplebudget_orchestrator__read","tool_input":{}}""");
    Assert.Contains("mcp_gateway_only", HookEventPlan.HooksFor("PreToolUse", payload.ToolName));
    Assert.DoesNotContain("mongo_review_guard", HookEventPlan.HooksFor("PreToolUse", payload.ToolName));
  }
}
