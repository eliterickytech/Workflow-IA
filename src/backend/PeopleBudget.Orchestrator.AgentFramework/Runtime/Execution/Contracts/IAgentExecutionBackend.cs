using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;

public interface IAgentExecutionBackend
{
  string Name { get; }
  bool CanHandle(string backendName);
  Task<AgentExecutionResult> ExecuteAsync(AgentExecutionRequest request, CancellationToken ct = default);
}

public interface IAgentExecutionBackendResolver
{
  Task<AgentExecutionResult> ExecuteAsync(AgentExecutionRequest request, CancellationToken ct = default);
}
