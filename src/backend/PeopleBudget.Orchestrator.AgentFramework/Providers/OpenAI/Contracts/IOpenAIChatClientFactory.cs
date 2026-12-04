using Microsoft.Extensions.AI;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;

public interface IOpenAIChatClientFactory
{
  IChatClient Create(AgentConnectionInfo connection);
}
