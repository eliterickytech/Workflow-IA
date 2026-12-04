using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

/// <summary>
/// Adaptador do catalogo MCP para os conjuntos C# executados na API.
/// A exposicao HTTP aos harnesses pertence ao gateway /mcp. Nao inicia
/// servidores externos nem usa credenciais compartilhadas ou do ambiente.
/// </summary>
public interface IMcpTransportClient
{
  /// <summary>Invoca uma tool (`tools/call`) no servidor.</summary>
  Task<MCPToolResult> InvokeToolAsync(
    McpServer server,
    string toolName,
    Dictionary<string, object> parameters,
    string? apiKey = null,
    CancellationToken ct = default);

  /// <summary>Descobre as tools anunciadas pelo servidor (`tools/list`).</summary>
  Task<IReadOnlyList<McpDiscoveredTool>> ListToolsAsync(
    McpServer server,
    string? apiKey = null,
    CancellationToken ct = default);
}
