using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;

public interface IAgentExecutionBackendNameResolver
{
  string Resolve(AgentExecutionRequest request);
}
