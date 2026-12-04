using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Host unico das tools proprias do orquestrador (RIC-228). Compoe os conjuntos
/// registrados — Jira, leitura de banco e tracking de workflow — e e consultado
/// TANTO pelo gateway MCP quanto pelo provider de tools do agente.
///
/// A identidade do servidor proprio e o marcador <c>{ORCHESTRATOR_NATIVE}</c> no
/// comando do registro do catalogo, e nao o nome: o nome e editavel pelo admin na
/// tela de MCP, entao amarrar a deteccao nele quebraria em silencio no dia em que
/// alguem renomeasse o servidor. O marcador tambem nao aponta mais para um
/// executavel — enquanto apontava, um binario velho ou nao publicado tirava as
/// tools do ar (RIC-180).
/// </summary>
public sealed class NativeOrchestratorMcpToolHost : INativeMcpToolHost
{
  /// <summary>Marca as invocacoes resolvidas sem processo filho, para separa-las
  /// das que passaram pelo pool na telemetria.</summary>
  public const string InProcessInvocationSource = "mcp-gateway-in-process";

  private readonly IReadOnlyList<INativeMcpToolSet> _toolSets;
  private readonly IReadOnlyList<NativeMcpTool> _tools;
  private readonly NativeMcpInvocationContext _context;

  public NativeOrchestratorMcpToolHost(
    IEnumerable<INativeMcpToolSet> toolSets, NativeMcpInvocationContext? context = null)
  {
    _toolSets = toolSets.ToList();
    _tools = _toolSets.SelectMany(set => set.Tools).ToList();
    _context = context ?? new NativeMcpInvocationContext();
  }

  public IReadOnlyList<NativeMcpTool> Tools => _tools;

  /// <inheritdoc />
  public IReadOnlyList<NativeMcpTool> ToolsFor(Domain.ValueObjects.UserCapabilityProfile profile)
    => _tools.Where(tool => McpServerApplicability.IsOfferedTo(tool, profile)).ToList();

  /// <inheritdoc />
  public bool Owns(string? serverCommand)
    => !string.IsNullOrWhiteSpace(serverCommand)
       && (serverCommand == INativeMcpToolHost.NativeMarker || NativeMcpConnector.Key(serverCommand) is not null);

  public async Task<MCPToolResult> InvokeAsync(
    string toolName,
    Dictionary<string, object> parameters,
    CancellationToken ct = default,
    NativeMcpServerContext? server = null)
  {
    var startedAt = DateTime.UtcNow;
    var previous = _context.Server;
    _context.Server = server;
    var arguments = (IReadOnlyDictionary<string, object>)(parameters ?? []);
    var accessMode = MCPToolAccessModeResolver.Resolve(null, toolName);

    try
    {
      var toolSet = _toolSets.FirstOrDefault(set => set.Handles(toolName)
        && set.Tools.Any(tool => tool.Name == toolName && tool.ConnectorKey == server?.ConnectorKey))
        ?? throw new ArgumentException($"Tool '{toolName}' nao e servida em processo.");

      var output = await toolSet.InvokeAsync(toolName, arguments, ct);

      return new MCPToolResult(
        true,
        output,
        ToolName: toolName,
        AccessMode: accessMode,
        StartedAt: startedAt,
        CompletedAt: DateTime.UtcNow,
        AuthenticationSource: "current-user",
        InvocationSource: InProcessInvocationSource);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return new MCPToolResult(
        false,
        string.Empty,
        ex.Message,
        ToolName: toolName,
        AccessMode: accessMode,
        StartedAt: startedAt,
        CompletedAt: DateTime.UtcNow,
        AuthenticationSource: "current-user",
        InvocationSource: InProcessInvocationSource);
    }
    finally { _context.Server = previous; }
  }
}
