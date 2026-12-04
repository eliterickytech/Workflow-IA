using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

/// <summary>Gateway MCP (RIC-190 fase 2): agrega os servidores ATIVOS do catalogo
/// mcp_servers num unico endpoint MCP da API. As tools sao anunciadas como
/// <c>{servidor}__{tool}</c> e a invocacao roteia pelo pipeline padrao
/// (<see cref="IMCPClient"/>), preservando politica, credencial por usuario e
/// telemetria. Consumidores externos (VS Code, Claude Code, Codex) precisam de
/// UMA entrada estatica de configuracao apontando para o endpoint.</summary>
public interface IMcpGatewayService
{
  Task<IReadOnlyList<McpGatewayToolDescriptor>> ListToolsAsync(CancellationToken ct = default);

  Task<MCPToolResult> InvokeAsync(
    string gatewayToolName,
    Dictionary<string, object> parameters,
    Guid? userId,
    CancellationToken ct = default);
}
