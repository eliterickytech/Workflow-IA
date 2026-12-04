using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

/// <summary>
/// Tool anunciada por um servidor MCP no handshake `tools/list`.
/// <paramref name="InputSchemaJson"/> carrega o JSON Schema nativo dos argumentos
/// (o `inputSchema` do protocolo MCP) como texto — neutro, sem acoplar a camada
/// Application a tipos do framework de IA. Fica nulo quando o servidor nao anuncia
/// schema; nesse caso o consumidor cai no wrapper generico de argumentos.
/// </summary>
public record McpDiscoveredTool(string Name, string? Description, string? InputSchemaJson = null);
