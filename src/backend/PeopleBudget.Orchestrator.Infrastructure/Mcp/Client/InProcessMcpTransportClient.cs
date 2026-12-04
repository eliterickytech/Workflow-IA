using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

/// <summary>Adaptador de compatibilidade: todos os conectores executam C# dentro da API.</summary>
public sealed class InProcessMcpTransportClient(IServiceProvider services) : IMcpTransportClient
{
  public async Task<MCPToolResult> InvokeToolAsync(McpServer server, string toolName,
    Dictionary<string, object> parameters, string? apiKey = null, CancellationToken ct = default)
  {
    var host = services.GetRequiredService<INativeMcpToolHost>();
    if (!server.IsActive || !host.Owns(server.Command)) return new MCPToolResult(false, "", MigrationRequired, server.Name, toolName);
    if (server.IsToolDisabled(toolName)) return new MCPToolResult(false, "", "Ferramenta desativada no catalogo.", server.Name, toolName);
    return await host.InvokeAsync(toolName, parameters, ct, new NativeMcpServerContext(server.Name, server.ProjectId,
      server.Environment, NativeMcpConnector.Key(server.Command))) with { ServerName = server.Name };
  }

  public Task<IReadOnlyList<McpDiscoveredTool>> ListToolsAsync(McpServer server, string? apiKey = null, CancellationToken ct = default)
  {
    var host = services.GetRequiredService<INativeMcpToolHost>();
    if (!host.Owns(server.Command)) throw new InvalidOperationException(MigrationRequired);
    IReadOnlyList<McpDiscoveredTool> tools = host.Tools.Where(t => NativeMcpConnector.BelongsTo(t, server.Command))
      .Select(t => new McpDiscoveredTool(t.Name, t.Description, t.InputSchemaJson)).ToArray();
    return Task.FromResult(tools);
  }
  internal const string MigrationRequired = "Conectores MCP externos nao sao executados. Atualize o catalogo pela migration de conectores C# do MAF; o unico endpoint MCP e /mcp da API .NET.";
}
