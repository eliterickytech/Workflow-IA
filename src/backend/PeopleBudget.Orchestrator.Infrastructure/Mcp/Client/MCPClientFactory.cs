using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

/// <summary>
/// Resolve o servidor por nome e despacha para o conjunto C# correspondente.
/// O adaptador rejeita configuracoes MCP externas ainda nao migradas.
/// Credenciais sao individuais e resolvidas no contexto do usuario/projeto.
/// </summary>
public class MCPClientFactory
{
  private readonly IMcpServerRepository _serverRepository;
  private readonly IMcpTransportClient _transportClient;
  private readonly ISecretProtector _secretProtector;
  private readonly ILogger<MCPClientFactory> _logger;
  private readonly IServiceProvider? _services;

  public MCPClientFactory(
    IMcpServerRepository serverRepository,
    IMcpTransportClient transportClient,
    ISecretProtector secretProtector,
    ILogger<MCPClientFactory> logger,
    IServiceProvider? services = null)
  {
    _serverRepository = serverRepository;
    _transportClient = transportClient;
    _secretProtector = secretProtector;
    _logger = logger;
    _services = services;
  }

  /// <summary>Handshake real com o servidor (`tools/list`), com nome + descricao —
  /// base do reconcile de tools na ativacao.</summary>
  public async Task<IReadOnlyList<McpDiscoveredTool>> DiscoverToolsOnServerAsync(
    string serverName,
    CancellationToken ct = default,
    string? apiKey = null)
  {
    var server = await _serverRepository.GetByNameAsync(serverName, ct);
    if (server is null)
      return Array.Empty<McpDiscoveredTool>();

    var native = _services?.GetService<INativeMcpToolHost>();
    if (native?.Owns(server.Command) == true)
      return native.Tools.Where(tool => NativeMcpConnector.BelongsTo(tool, server.Command))
        .Select(tool => new McpDiscoveredTool(tool.Name, tool.Description, tool.InputSchemaJson)).ToArray();

    return await _transportClient.ListToolsAsync(server, ResolveEffectiveApiKey(apiKey, server), ct);
  }

  public async Task<MCPToolResult> InvokeToolOnServerAsync(
    string serverName,
    string toolName,
    Dictionary<string, object> parameters,
    CancellationToken ct = default,
    string? apiKey = null,
    string? authenticationSource = null,
    string? invocationSource = null,
    MCPInvocationContext? invocationContext = null)
  {
    var server = await _serverRepository.GetByNameAsync(serverName, ct);
    if (server is null)
      return new MCPToolResult(false, string.Empty, $"MCP server '{serverName}' was not found.", serverName, toolName);

    if (!server.IsActive)
      return new MCPToolResult(false, string.Empty, $"MCP server '{serverName}' is not active.", serverName, toolName);

    if (server.IsToolDisabled(toolName))
      return new MCPToolResult(false, string.Empty, $"MCP tool '{toolName}' is disabled on server '{serverName}'.", serverName, toolName);

    try
    {
      var native = _services?.GetService<INativeMcpToolHost>();
      if (native?.Owns(server.Command) == true)
        return await native.InvokeAsync(toolName, parameters, ct,
          new NativeMcpServerContext(server.Name, invocationContext?.ProjectId ?? server.ProjectId, server.Environment,
            NativeMcpConnector.Key(server.Command), invocationContext?.UserId?.Value))
          with { ServerName = serverName, AuthenticationSource = authenticationSource ?? "current-user" };
      return await _transportClient
        .InvokeToolAsync(server, toolName, parameters, ResolveEffectiveApiKey(apiKey, server), ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "MCP invocation failed for {Server}/{Tool}", serverName, toolName);
      return new MCPToolResult(false, string.Empty, ex.Message, serverName, toolName);
    }
  }

  /// <summary>Mapeia o `Transport` do cadastro para o tipo de cliente
  /// ("stdio" | "http"). Vazio/nulo cai em stdio (default do aggregate); qualquer
  /// variante HTTP do select do Portal (StreamableHttp, Sse, Http) vai para o
  /// cliente streamable HTTP.</summary>
  public static string ResolveTransportKind(string? transport)
  {
    var normalized = transport?.Trim().ToLowerInvariant();
    return normalized is null or "" or "stdio" ? "stdio" : "http";
  }

  /// <summary>
  /// Credencial da chamada — a do USUARIO, ja em claro, e so ela.
  ///
  /// <para>Havia aqui um fallback para a chave compartilhada do cadastro do servidor. Quem nao
  /// tivesse credencial propria seguia com a de outra pessoa perante o servico externo, o que
  /// falsifica autoria na origem. Sem credencial do usuario, a chamada vai sem chave e o
  /// servidor recusa — falha honesta e diagnosticavel.</para>
  /// </summary>
  private static string? ResolveEffectiveApiKey(string? apiKeyOverride, McpServer server)
    => string.IsNullOrWhiteSpace(apiKeyOverride) ? null : apiKeyOverride;
}
