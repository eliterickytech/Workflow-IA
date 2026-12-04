using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Catalog;

/// <summary>
/// Descoberta de tools para a ativacao no Portal.
///
/// <para>Para o servidor que E o proprio orquestrador, a lista vem do
/// <see cref="INativeMcpToolHost"/> — nao ha handshake a fazer, porque nao existe processo do
/// outro lado: as tools sao atendidas dentro da API e o catalogo de cada conjunto e conhecido em
/// tempo de compilacao.</para>
///
/// <para>Sem esse desvio o cadastro proprio ficava congelado. O transporte tentava executar o
/// marcador (<c>{ORCHESTRATOR_NATIVE}</c>) como se fosse um comando de shell, falhava, e a
/// ativacao seguia com as tools do seed — foi assim que o catalogo parou em 16 enquanto os
/// conjuntos ja serviam 20, deixando <c>product_db_aggregate</c>, <c>explain</c>,
/// <c>indexes</c> e <c>stats</c> implementadas e inalcancaveis pelo agente.</para>
///
/// <para>Servidores de terceiros seguem pelo handshake normal, com teto de tempo: a ativacao no
/// Portal nao pode ficar pendurada num servidor que nao responde (npx baixando pacote, rede
/// lenta). Estourou o teto, devolve vazio e a ativacao segue com as tools do seed.</para>
/// </summary>
public class McpToolDiscovery : IMcpToolDiscovery
{
  private static readonly TimeSpan DiscoveryTimeout = TimeSpan.FromSeconds(90);

  private readonly MCPClientFactory _clientFactory;
  private readonly INativeMcpToolHost _nativeHost;
  private readonly IMcpServerRepository _servers;

  public McpToolDiscovery(
    MCPClientFactory clientFactory,
    INativeMcpToolHost nativeHost,
    IMcpServerRepository servers)
  {
    _clientFactory = clientFactory;
    _nativeHost = nativeHost;
    _servers = servers;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<McpDiscoveredTool>> DiscoverAsync(
    string serverName,
    CancellationToken ct = default,
    string? apiKey = null)
  {
    var server = await _servers.GetByNameAsync(serverName, ct);

    if (_nativeHost.Owns(server?.Command))
    {
      return _nativeHost.Tools
        .Where(tool => NativeMcpConnector.BelongsTo(tool, server!.Command))
        .Where(tool => Application.Models.Data.ProductDatabaseTools.BelongsTo(tool.Name, server!.Environment))
        .Select(tool => new McpDiscoveredTool(tool.Name, tool.Description, tool.InputSchemaJson))
        .ToList();
    }

    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    cts.CancelAfter(DiscoveryTimeout);

    try
    {
      return await _clientFactory.DiscoverToolsOnServerAsync(serverName, cts.Token, apiKey);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      return Array.Empty<McpDiscoveredTool>();
    }
  }
}
