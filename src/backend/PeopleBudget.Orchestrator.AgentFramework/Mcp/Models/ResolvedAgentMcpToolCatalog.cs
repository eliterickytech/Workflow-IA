using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <summary>Tools MCP resolvidas para um agente numa execucao.</summary>
/// <param name="Tools">Tools que o agente recebe.</param>
/// <param name="AllowedToolNames">Nomes de tool que a execucao pode invocar.</param>
/// <param name="AllowedServers">Servidores que a execucao pode alcancar.</param>
/// <param name="Profile">Perfil de capacidades do projeto da execucao; nulo vale como perfil
/// vazio, que so aceita itens universais.</param>
public sealed record ResolvedAgentMcpToolCatalog(
  IReadOnlyList<ResolvedAgentMcpTool> Tools,
  IReadOnlyCollection<string> AllowedToolNames,
  IReadOnlyCollection<string> AllowedServers,
  UserCapabilityProfile? Profile = null);
