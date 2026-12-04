using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;

public interface IAgentConnectionInfoResolver
{
  AgentConnectionInfo Resolve(AgentExecutionRequest request);
}
