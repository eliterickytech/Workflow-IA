using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

public interface IAgentMcpToolCatalog
{
  /// <summary>Tools MCP que o agente recebe na execucao: as das skills vinculadas, cortadas
  /// pelo que o projeto da execucao pode usar.</summary>
  /// <param name="agent">Agente da etapa.</param>
  /// <param name="projectId">Projeto da execucao; sem ele valem apenas os itens universais.</param>
  /// <param name="ct">Cancelamento.</param>
  Task<ResolvedAgentMcpToolCatalog> ResolveAsync(Agent agent, Guid? projectId, CancellationToken ct = default);
}
