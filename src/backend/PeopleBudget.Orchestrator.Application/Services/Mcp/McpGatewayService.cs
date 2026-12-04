using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.Application.Services.Mcp;

/// <summary>Implementacao do gateway MCP (RIC-190 fase 2). tools/list e DINAMICO:
/// le o catalogo a cada chamada (servidores ativos, tools habilitadas), com o
/// JSON Schema nativo do handshake quando o servidor de origem responde (falha
/// de um servidor nao derruba a listagem — as tools dele caem no schema
/// permissivo). A invocacao delega ao <see cref="IMCPClient"/> com
/// AllowedServers restrito ao servidor do prefixo, preservando politica,
/// credencial por usuario e telemetria.
///
/// RIC-205, duas mudancas: (1) o servidor PROPRIO e resolvido EM PROCESSO pelo
/// <see cref="INativeMcpToolHost"/> — nem tools/list nem tools/call lancam o
/// <c>pb-mcp.exe</c>, tirando do caminho critico um binario publicado a mao;
/// (2) o catalogo passa a respeitar o ESCOPO DE PROJETO (RIC-87), que faltava
/// aqui — o endpoint listava e executava tools de servidores de qualquer
/// projeto para qualquer usuario autenticado.
///
/// O catalogo tambem respeita o <c>Requires</c>: servidor e tool propria so sao
/// anunciados, e so executam, para projeto cujo perfil de capacidades os satisfaz
/// (<see cref="McpServerApplicability"/>).</summary>
public sealed class McpGatewayService : IMcpGatewayService
{
  public const string ToolNameSeparator = "__";

  /// <summary>Nome da entrada do gateway na configuracao de MCP de todo harness. As CLIs
  /// prefixam as tools com ele: <c>mcp__peoplebudget__{servidor}__{tool}</c>.</summary>
  public const string HarnessEntryName = "peoplebudget";
  public const string InvocationSource = "mcp-gateway";

  /// <summary>Acao gravada na auditoria a cada tool executada pelo gateway.</summary>
  public const string AuditAction = "mcp tool call";

  /// <summary>Tempo maximo de handshake POR servidor (RIC-207). Generoso de
  /// proposito: com o pool aquecido o conjunto responde em ~1,1s, mas a primeira
  /// chamada de um servidor que baixa pacote precisa de folga. O que importa e o
  /// teto existir — sem ele nao ha teto nenhum.</summary>
  public static readonly TimeSpan HandshakeBudget = TimeSpan.FromSeconds(10);

  private static readonly IReadOnlyDictionary<string, string> EmptySchemas
    = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

  /// <summary>Validade do schema obtido no handshake de um servidor de terceiros.</summary>
  public static readonly TimeSpan SchemaCacheTtl = TimeSpan.FromMinutes(30);

  /// <summary>Validade de um handshake que falhou ou estourou o orcamento: curta, para o servidor
  /// voltar logo quando subir, mas sem fazer toda listagem esperar o orcamento inteiro de novo.</summary>
  public static readonly TimeSpan FailedSchemaCacheTtl = TimeSpan.FromMinutes(2);

  /// <summary>
  /// Schemas por servidor, entre requisicoes (o servico e scoped). Antes, todo <c>tools/list</c>
  /// refazia o handshake com cada servidor: medido em 13/10/2026, a listagem levou 22s com quatro
  /// servidores estourando os 10s, e o cliente MCP do harness desistia antes, o que fazia as tools
  /// do gateway falharem sem detalhe. A chave inclui <c>UpdatedAt</c>: editar o servidor invalida.
  /// </summary>
  private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (IReadOnlyDictionary<string, string> Schemas, DateTime ExpiresAt)> SchemaCache = new();

  private readonly IMcpServerRepository _servers;
  private readonly IMcpTransportClient _transportClient;
  private readonly IMCPClient _mcpClient;
  private readonly ISecretProtector _secretProtector;
  private readonly INativeMcpToolHost _nativeTools;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserCapabilityProfileResolver _profiles;
  private readonly IAuditLogService _audit;
  private readonly ILogger<McpGatewayService> _logger;

  private readonly TimeSpan _handshakeBudget;
  private readonly IMcpCredentialResolver? _credentials;

  public McpGatewayService(
    IMcpServerRepository servers,
    IMcpTransportClient transportClient,
    IMCPClient mcpClient,
    ISecretProtector secretProtector,
    INativeMcpToolHost nativeTools,
    ICurrentUserService currentUser,
    IUserCapabilityProfileResolver profiles,
    IAuditLogService audit,
    ILogger<McpGatewayService> logger,
    IMcpCredentialResolver? credentials = null)
    : this(servers, transportClient, mcpClient, secretProtector, nativeTools, currentUser, profiles, audit, logger, HandshakeBudget, credentials)
  {
  }

  /// <summary>Sobrecarga com o orcamento de handshake explicito. Existe para o teste
  /// poder provar o comportamento de estouro sem esperar os 10s reais; a producao usa
  /// sempre o construtor acima.</summary>
  public McpGatewayService(
    IMcpServerRepository servers,
    IMcpTransportClient transportClient,
    IMCPClient mcpClient,
    ISecretProtector secretProtector,
    INativeMcpToolHost nativeTools,
    ICurrentUserService currentUser,
    IUserCapabilityProfileResolver profiles,
    IAuditLogService audit,
    ILogger<McpGatewayService> logger,
    TimeSpan handshakeBudget,
    IMcpCredentialResolver? credentials = null)
  {
    _credentials = credentials;
    _handshakeBudget = handshakeBudget;
    _servers = servers;
    _transportClient = transportClient;
    _mcpClient = mcpClient;
    _secretProtector = secretProtector;
    _nativeTools = nativeTools;
    _currentUser = currentUser;
    _profiles = profiles;
    _audit = audit;
    _logger = logger;
  }

  public async Task<IReadOnlyList<McpGatewayToolDescriptor>> ListToolsAsync(CancellationToken ct = default)
  {
    var profile = await ResolveProfileAsync(ct);
    var servers = await InScopeServersAsync(profile, ct);
    var withheldOwnTools = WithheldOwnTools(profile);

    var handshakes = await Task.WhenAll(
      servers.Select(server => ResolveSchemasWithinBudgetAsync(server, ct)));

    var descriptors = new List<McpGatewayToolDescriptor>();

    for (var index = 0; index < servers.Count; index++)
    {
      var server = servers[index];
      var schemas = handshakes[index];

      var ownServer = _nativeTools.Owns(server.Command);

      foreach (var (toolName, description) in AnnouncedTools(server, profile))
      {
        if (ownServer && (withheldOwnTools.Contains(toolName)
            || !Models.Data.ProductDatabaseTools.BelongsTo(toolName, server.Environment)))
          continue;

        schemas.TryGetValue(toolName, out var schemaJson);
        descriptors.Add(new McpGatewayToolDescriptor(
          $"{server.Name}{ToolNameSeparator}{toolName}",
          string.IsNullOrWhiteSpace(description)
            ? $"Tool {toolName} do servidor MCP {server.Name}."
            : description,
          schemaJson));
      }
    }

    return descriptors;
  }

  public async Task<MCPToolResult> InvokeAsync(
    string gatewayToolName,
    Dictionary<string, object> parameters,
    Guid? userId,
    CancellationToken ct = default)
  {
    var result = await InvokeCoreAsync(gatewayToolName, parameters, userId, ct);
    await RecordCallAsync(gatewayToolName, result, userId, ct);
    return result;
  }

  /// <summary>
  /// Registra a chamada na auditoria com o servidor e a tool. A auditoria de requisicao so
  /// grava "POST /mcp", e por ela nao da para dizer qual integracao esta em uso.
  /// Falha ao registrar nao derruba a chamada, que ja aconteceu.
  /// </summary>
  private async Task RecordCallAsync(string gatewayToolName, MCPToolResult result, Guid? userId, CancellationToken ct)
  {
    try
    {
      await _audit.RecordAsync(
        AuditAction,
        (userId ?? _currentUser.UserId)?.ToString() ?? string.Empty,
        _currentUser.Email ?? string.Empty,
        details: new Dictionary<string, string>(StringComparer.Ordinal)
        {
          ["tool"] = gatewayToolName ?? string.Empty,
          ["server"] = result.ServerName ?? string.Empty,
          ["success"] = result.Success ? "true" : "false"
        },
        ct: ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Gateway MCP: chamada de '{Tool}' nao registrada na auditoria.", gatewayToolName);
    }
  }

  private async Task<MCPToolResult> InvokeCoreAsync(
    string gatewayToolName,
    Dictionary<string, object> parameters,
    Guid? userId,
    CancellationToken ct)
  {
    var name = (gatewayToolName ?? string.Empty).Trim();
    var separatorIndex = name.IndexOf(ToolNameSeparator, StringComparison.Ordinal);

    if (separatorIndex <= 0 || separatorIndex + ToolNameSeparator.Length >= name.Length)
    {
      return new MCPToolResult(
        false,
        string.Empty,
        $"Tool '{gatewayToolName}' invalida no gateway. Formato esperado: {{servidor}}{ToolNameSeparator}{{tool}}.",
        ToolName: gatewayToolName,
        InvocationSource: InvocationSource);
    }

    var serverName = name[..separatorIndex];
    var toolName = name[(separatorIndex + ToolNameSeparator.Length)..];

    var profile = await ResolveProfileAsync(ct);

    var server = (await InScopeServersAsync(profile, ct))
      .FirstOrDefault(s => string.Equals(s.Name, serverName, StringComparison.OrdinalIgnoreCase));

    if (server is null)
    {
      return new MCPToolResult(
        false,
        string.Empty,
        $"Servidor MCP '{serverName}' nao esta disponivel neste projeto.",
        ServerName: serverName,
        ToolName: toolName,
        InvocationSource: InvocationSource);
    }

    if (_nativeTools.Owns(server.Command))
    {
      if (WithheldOwnTools(profile).Contains(toolName))
      {
        return new MCPToolResult(
          false,
          string.Empty,
          $"Tool '{toolName}' nao esta disponivel neste projeto.",
          ServerName: serverName,
          ToolName: toolName,
          InvocationSource: InvocationSource);
      }

      if (!AnnouncedTools(server, profile).Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase))
          || !Models.Data.ProductDatabaseTools.BelongsTo(toolName, server.Environment))
      {
        return new MCPToolResult(
          false,
          string.Empty,
          $"Tool '{toolName}' nao esta cadastrada no servidor '{serverName}'.",
          ServerName: serverName,
          ToolName: toolName,
          InvocationSource: InvocationSource);
      }

      var context = new NativeMcpServerContext(server.Name, _currentUser.ActiveProjectId ?? server.ProjectId, server.Environment, NativeMcpConnector.Key(server.Command), userId);
      return await _nativeTools.InvokeAsync(toolName, parameters, ct, context) with { ServerName = serverName };
    }

    return await _mcpClient.InvokeToolAsync(
      toolName,
      parameters,
      ct,
      new MCPInvocationContext(
        UserId: userId is Guid userGuid ? new UserId(userGuid) : null,
        InvocationSource: InvocationSource,
        AllowWrite: true,
        AllowedServers: new[] { serverName }));
  }

  /// <summary>Servidores ATIVOS visiveis para o usuario da requisicao e aplicaveis ao
  /// projeto dele. O corte por projeto (RIC-87) e o mesmo do CRUD REST de MCP; sem ele o
  /// gateway expunha o catalogo inteiro a qualquer usuario autenticado.</summary>
  private async Task<IReadOnlyList<McpServerAggregate>> InScopeServersAsync(
    UserCapabilityProfile profile,
    CancellationToken ct)
  {
    var servers = await _servers.GetAllAsync(ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);

    return servers
      .ApplyScope(scope)
      .Where(server => McpServerApplicability.IsOfferedTo(server, null, profile))
      .ToList();
  }

  /// <summary>Perfil de capacidades de quem chama. Sem usuario ou sem projeto ativo nao ha
  /// perfil a consultar, e valem apenas os itens universais.</summary>
  private async Task<UserCapabilityProfile> ResolveProfileAsync(CancellationToken ct)
    => _currentUser.UserId is { } userId && _currentUser.ActiveProjectId is { } projectId
      ? await _profiles.ResolveAsync(userId, projectId, ct)
      : UserCapabilityProfile.Empty;

  /// <summary>
  /// Tools que o gateway anuncia e aceita executar num servidor.
  ///
  /// <para><b>Paridade Portal x harness.</b> No Portal o MAF entrega ao agente TODA tool propria
  /// do host; aqui so passavam as listadas no cadastro do servidor. Cada tool nova nascia invisivel
  /// no harness ate alguem escrever uma migration, e o agente da sessao respondia que "nao tinha
  /// ferramenta" para o que o Portal fazia. Agora o servidor proprio anuncia tambem toda tool do host
  /// que o perfil recebe e que o cadastro nao lista; o que o admin DESLIGOU no Portal continua fora.
  /// Servidor de terceiros segue so com o cadastro.</para>
  /// </summary>
  private IEnumerable<(string Name, string? Description)> AnnouncedTools(McpServerAggregate server, UserCapabilityProfile profile)
  {
    var enabled = server.Tools.Where(tool => tool.IsEnabled).Select(tool => (tool.Name, (string?)tool.Description));
    if (!_nativeTools.Owns(server.Command))
      return enabled;

    var implemented = _nativeTools.ToolsFor(profile).Where(tool => NativeMcpConnector.BelongsTo(tool, server.Command)).ToList();
    if (NativeMcpConnector.Key(server.Command) is not null)
      enabled = enabled.Where(tool => implemented.Any(native => native.Name == tool.Name));

    var listed = server.Tools.Select(tool => tool.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var fromHost = implemented
      .Where(tool => !listed.Contains(tool.Name))
      .Select(tool => (tool.Name, (string?)tool.Description));
    return enabled.Concat(fromHost);
  }

  /// <summary>Tools proprias que o perfil NAO satisfaz. O cadastro do servidor proprio lista
  /// todas; estas ficam fora do anuncio e da execucao.</summary>
  private HashSet<string> WithheldOwnTools(UserCapabilityProfile profile)
  {
    var offered = _nativeTools.ToolsFor(profile).Select(tool => tool.Name);

    return _nativeTools.Tools
      .Select(tool => tool.Name)
      .Except(offered, StringComparer.OrdinalIgnoreCase)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>Schemas do servidor proprio saem do host em processo (conhecidos em
  /// tempo de compilacao); os de terceiros continuam vindo do handshake.</summary>
  private async Task<IReadOnlyDictionary<string, string>> ResolveSchemasAsync(
    McpServerAggregate server,
    CancellationToken ct)
  {
    if (!_nativeTools.Owns(server.Command))
      return await FetchNativeSchemasAsync(server, ct);

    return _nativeTools.Tools.Where(tool => NativeMcpConnector.BelongsTo(tool, server.Command)).ToDictionary(
      tool => tool.Name,
      tool => tool.InputSchemaJson,
      StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Handshake de um servidor com orcamento de tempo PROPRIO (RIC-207).
  ///
  /// Sem isso, um unico servidor lento define o tempo do endpoint inteiro: medido
  /// em 31/07/2026, a primeira chamada com 6 servidores passou de 40s porque dois
  /// deles baixam pacote no primeiro uso (`npx -y`, `uvx`) e um terceiro vai na
  /// rede. Como todo cliente MCP faz <c>tools/list</c> no handshake, um servidor
  /// mal cadastrado degradava a listagem para todos.
  ///
  /// Estourar o orcamento tem exatamente a MESMA consequencia que falhar: as tools
  /// daquele servidor caem no schema permissivo, e as dos outros seguem intactas.
  /// O cancelamento do CHAMADOR continua propagando — so o estouro do relogio e
  /// tratado como degradacao.
  /// </summary>
  private async Task<IReadOnlyDictionary<string, string>> ResolveSchemasWithinBudgetAsync(
    McpServerAggregate server,
    CancellationToken ct)
  {
    if (_nativeTools.Owns(server.Command))
      return await ResolveSchemasAsync(server, ct);

    var cacheKey = $"{server.Id}|{server.UpdatedAt.Ticks}";
    if (SchemaCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresAt > DateTime.UtcNow)
      return cached.Schemas;

    using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
    budget.CancelAfter(_handshakeBudget);

    IReadOnlyDictionary<string, string> schemas;
    try
    {
      schemas = await ResolveSchemasAsync(server, budget.Token);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      _logger.LogWarning(
        "Gateway MCP: handshake do servidor '{Server}' passou de {Budget}s e foi abandonado; "
        + "as tools dele caem no schema permissivo. Os demais servidores nao foram afetados.",
        server.Name,
        _handshakeBudget.TotalSeconds);

      schemas = EmptySchemas;
    }

    var ttl = schemas.Count > 0 ? SchemaCacheTtl : FailedSchemaCacheTtl;
    SchemaCache[cacheKey] = (schemas, DateTime.UtcNow.Add(ttl));
    return schemas;
  }

  /// <summary>Handshake tools/list no servidor de origem para expor o schema
  /// NATIVO dos argumentos (mesmo padrao do HybridAgentToolProvider). Falha vira
  /// dicionario vazio — a tool cai no schema permissivo do endpoint.
  /// <para>Servidor que pede token sobe com o token do usuario da requisicao. Sem token o
  /// handshake nao acontece: subir o <c>azure-devops</c> sem PAT abria o login interativo e
  /// segurava o processo.</para></summary>
  private async Task<IReadOnlyDictionary<string, string>> FetchNativeSchemasAsync(
    McpServerAggregate server,
    CancellationToken ct)
  {
    try
    {
      string? token = null;
      if (server.RequiresUserToken)
      {
        if (_credentials is null || _currentUser.UserId is not { } userId)
          return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var resolution = await _credentials.ResolveAsync(userId, server, _currentUser.ActiveProjectId, ct);
        if (resolution.Credential is null)
          return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        token = resolution.Credential.Token;
      }

      var discovered = await _transportClient.ListToolsAsync(server, apiKey: token, ct);

      return discovered
        .Where(tool => !string.IsNullOrWhiteSpace(tool.InputSchemaJson))
        .GroupBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.First().InputSchemaJson!, StringComparer.OrdinalIgnoreCase);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogDebug(ex,
        "Gateway MCP: falha no handshake de schemas do servidor '{Server}'; tools caem no schema permissivo.",
        server.Name);
      return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }
  }
}
