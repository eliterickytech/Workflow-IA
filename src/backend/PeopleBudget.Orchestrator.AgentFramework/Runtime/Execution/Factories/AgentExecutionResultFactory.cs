using Microsoft.Agents.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;

public class AgentExecutionResultFactory : IAgentExecutionResultFactory
{
  public AgentExecutionResult CreateSuccess(
    string backendName,
    AgentResponse response,
    IReadOnlyCollection<MCPToolResult>? toolInvocations = null,
    CliUsage? usage = null)
  {
    var responseText = response.ToString();
    var output = string.IsNullOrWhiteSpace(responseText)
      ? response.ToString()
      : responseText.Trim();

    return new AgentExecutionResult(
      backendName,
      true,
      output,
      null,
      0,
      output,
      null,
      toolInvocations,
      TimedOut: false,
      Usage: usage);
  }

  public AgentExecutionResult CreateTimeoutFailure(
    string backendName,
    int timeoutMinutes)
  {
    var error = $"Execution backend '{backendName}' exceeded timeout of {timeoutMinutes} minute(s).";
    return new AgentExecutionResult(
      backendName,
      false,
      string.Empty,
      error,
      null,
      string.Empty,
      error,
      null,
      TimedOut: true);
  }

  public AgentExecutionResult CreateUnhandledFailure(
    string backendName,
    Exception exception)
  {
    return new AgentExecutionResult(
      backendName,
      false,
      string.Empty,
      exception.Message,
      null,
      string.Empty,
      exception.ToString());
  }
}
