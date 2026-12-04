using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

public interface IAgentToolProvider
{
  Task<ProvidedAgentTools> CreateAsync(AgentExecutionRequest request, CancellationToken ct = default);
}
