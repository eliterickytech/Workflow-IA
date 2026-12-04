using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Factories;

public class AgentExecutionResultFactoryTests
{
  private static AgentResponse ResponseWith(string text)
    => new(new ChatMessage(ChatRole.Assistant, text));

  [Fact]
  public void CreateSuccess_NonEmptyResponse_TrimsOutputAndFillsSuccessFields()
  {
    var factory = new AgentExecutionResultFactory();

    // ToString() retorna o texto cru ("  hello world  "); como nao e branco,
    // o output final e o Trim().
    var result = factory.CreateSuccess("openai", ResponseWith("  hello world  "));

    Assert.Equal("openai", result.BackendName);
    Assert.True(result.Success);
    Assert.Equal("hello world", result.Output);
    Assert.Null(result.Error);
    Assert.Equal(0, result.ExitCode);
    Assert.Equal("hello world", result.StandardOutput);
    Assert.Null(result.StandardError);
    Assert.Null(result.ToolInvocations);
  }

  [Fact]
  public void CreateSuccess_EmptyResponse_UsesRawToString()
  {
    var factory = new AgentExecutionResultFactory();

    // AgentResponse vazio -> ToString() = "" -> IsNullOrWhiteSpace verdadeiro
    // -> output = response.ToString() (tambem "").
    var result = factory.CreateSuccess("openai", new AgentResponse());

    Assert.True(result.Success);
    Assert.Equal(string.Empty, result.Output);
    Assert.Equal(string.Empty, result.StandardOutput);
    Assert.Equal(0, result.ExitCode);
  }

  [Fact]
  public void CreateSuccess_WithToolInvocations_PassesThemThrough()
  {
    var factory = new AgentExecutionResultFactory();
    var tools = new[] { new MCPToolResult(true, "tool-output") };

    var result = factory.CreateSuccess("azure-openai", ResponseWith("ok"), tools);

    Assert.Same(tools, result.ToolInvocations);
    Assert.Equal("azure-openai", result.BackendName);
  }

  [Fact]
  public void CreateTimeoutFailure_FormatsErrorAndMarksFailure()
  {
    var factory = new AgentExecutionResultFactory();

    var result = factory.CreateTimeoutFailure("claude-cli", 7);

    var expectedError = "Execution backend 'claude-cli' exceeded timeout of 7 minute(s).";
    Assert.False(result.Success);
    Assert.Equal("claude-cli", result.BackendName);
    Assert.Equal(string.Empty, result.Output);
    Assert.Equal(expectedError, result.Error);
    Assert.Null(result.ExitCode);
    Assert.Equal(string.Empty, result.StandardOutput);
    Assert.Equal(expectedError, result.StandardError);
    Assert.Null(result.ToolInvocations);
  }

  [Fact]
  public void CreateUnhandledFailure_UsesExceptionMessageAndFullString()
  {
    var factory = new AgentExecutionResultFactory();
    var exception = new InvalidOperationException("boom");

    var result = factory.CreateUnhandledFailure("openai", exception);

    Assert.False(result.Success);
    Assert.Equal("openai", result.BackendName);
    Assert.Equal(string.Empty, result.Output);
    Assert.Equal("boom", result.Error);
    Assert.Null(result.ExitCode);
    Assert.Equal(string.Empty, result.StandardOutput);
    Assert.Equal(exception.ToString(), result.StandardError);
  }
}
