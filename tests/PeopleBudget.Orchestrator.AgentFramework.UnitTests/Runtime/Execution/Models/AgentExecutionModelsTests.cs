using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Models;

public class AgentExecutionModelsTests
{
  [Fact]
  public void AgentExecutionRequest_OptionalMembersDefaultToNull()
  {
    var request = ExecutionTestFactory.CreateRequest();

    Assert.Null(request.Workspace);
    Assert.Null(request.UserId);
    Assert.Null(request.ExecutionId);
    Assert.Null(request.AllowedTools);
    Assert.Null(request.AllowedServers);
    Assert.Null(request.ActivityId);
  }

  [Fact]
  public void AgentExecutionRequest_ExposesRequiredMembers()
  {
    var activityId = Guid.NewGuid();
    var executionId = Guid.NewGuid();
    var request = ExecutionTestFactory.CreateRequest(
      activityId: activityId, executionId: executionId);

    Assert.Equal("DRHINOVORC-TEST", request.Activity);
    Assert.Equal("Create a controlled implementation", request.ActivityContext);
    Assert.Equal(new[] { "management" }, request.Projects);
    Assert.Equal("system instructions", request.Composed.Instructions);
    Assert.Equal(activityId, request.ActivityId);
    Assert.Equal(executionId, request.ExecutionId);
    Assert.Same(request.Workflow.Steps.Single(), request.Step);
  }

  [Fact]
  public void AgentExecutionRequest_WithExpression_OverridesSingleMember()
  {
    var request = ExecutionTestFactory.CreateRequest();
    var newConfig = new PeopleBudget.Orchestrator.Application.Models.Execution.ResolvedLlmConfig(
      "other-key", "gpt-4o", "https://example.com", "override");

    var updated = request with { LlmConfig = newConfig };

    Assert.Same(newConfig, updated.LlmConfig);
    Assert.Same(request.Agent, updated.Agent);
    Assert.NotEqual(request, updated);
  }

  [Fact]
  public void AgentExecutionResult_MinimalConstructor_LeavesOptionalMembersNull()
  {
    var result = new AgentExecutionResult("openai", true, "hello");

    Assert.Equal("openai", result.BackendName);
    Assert.True(result.Success);
    Assert.Equal("hello", result.Output);
    Assert.Null(result.Error);
    Assert.Null(result.ExitCode);
    Assert.Null(result.StandardOutput);
    Assert.Null(result.StandardError);
    Assert.Null(result.ToolInvocations);
  }

  [Fact]
  public void AgentExecutionResult_FullConstructor_AssignsAllMembers()
  {
    var tools = new[] { new MCPToolResult(true, "out") };
    var result = new AgentExecutionResult(
      "claude-cli", false, "output", "err", 2, "stdout", "stderr", tools);

    Assert.Equal("claude-cli", result.BackendName);
    Assert.False(result.Success);
    Assert.Equal("output", result.Output);
    Assert.Equal("err", result.Error);
    Assert.Equal(2, result.ExitCode);
    Assert.Equal("stdout", result.StandardOutput);
    Assert.Equal("stderr", result.StandardError);
    Assert.Same(tools, result.ToolInvocations);
  }

  [Fact]
  public void AgentExecutionResult_ValueEquality_HoldsForSameValues()
  {
    var a = new AgentExecutionResult("openai", true, "x");
    var b = new AgentExecutionResult("openai", true, "x");

    Assert.Equal(a, b);
    Assert.Equal(a.GetHashCode(), b.GetHashCode());
  }

  [Fact]
  public void ComposedPromptContext_ExposesMembersAndDetectsTokenChange()
  {
    var context = ComposedPromptContext.FromFlat("sys", "usr", 128);
    var different = context with { EstimatedTokens = 256 };

    Assert.Equal("sys", context.Instructions);
    Assert.Equal("usr", Assert.Single(context.Messages).Text);
    Assert.Equal(128, context.EstimatedTokens);
    Assert.NotEqual(different, context);
  }

  [Fact]
  public void ComposedPromptContext_FromFlat_CreatesSingleUserMessage()
  {
    var context = ComposedPromptContext.FromFlat("sys", "usr", 42);

    var message = Assert.Single(context.Messages);
    Assert.Equal(Microsoft.Extensions.AI.ChatRole.User, message.Role);
    Assert.Equal(42, context.EstimatedTokens);
  }
}
