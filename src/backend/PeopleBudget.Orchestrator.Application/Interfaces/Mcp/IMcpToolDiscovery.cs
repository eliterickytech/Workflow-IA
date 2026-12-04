using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

/// <summary>
/// Handshake de discovery com um servidor MCP (`tools/list`). Usado na ativacao
/// pelo Portal para reconciliar o cadastro de tools com o que o servidor anuncia.
/// Implementacao na Infrastructure (via MCPClientFactory); falha de comunicacao
/// retorna lista vazia, nunca excecao — a ativacao nao pode ser bloqueada.
/// </summary>
public interface IMcpToolDiscovery
{
  Task<IReadOnlyList<McpDiscoveredTool>> DiscoverAsync(
    string serverName,
    CancellationToken ct = default,
    string? apiKey = null);
}
