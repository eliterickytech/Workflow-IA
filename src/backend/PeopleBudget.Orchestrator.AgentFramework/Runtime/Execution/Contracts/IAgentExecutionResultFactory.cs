using Microsoft.Agents.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;

public interface IAgentExecutionResultFactory
{
  AgentExecutionResult CreateSuccess(
    string backendName,
    AgentResponse response,
    IReadOnlyCollection<MCPToolResult>? toolInvocations = null,
    CliUsage? usage = null);

  AgentExecutionResult CreateTimeoutFailure(
    string backendName,
    int timeoutMinutes);

  AgentExecutionResult CreateUnhandledFailure(
    string backendName,
    Exception exception);
}
