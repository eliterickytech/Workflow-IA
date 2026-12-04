using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp.Parsing;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <summary>
/// Monta o conjunto de tools do agente: as PROPRIAS do orquestrador, servidas em
/// processo pelo <see cref="INativeMcpToolHost"/>, e as tools MCP de terceiros.
/// Para as MCP, cada tool ganha o JSON Schema NATIVO anunciado pelo servidor (via
/// <c>tools/list</c>), de modo que o modelo veja os parametros tipados; a invocacao
/// continua sendo roteada pelo <c>IMCPClient</c>, preservando politica, autenticacao
/// por usuario e telemetria. Quando o schema nativo nao esta disponivel (servidor
/// fora do ar, sem schema), cai graciosamente no wrapper generico de argumento unico.
///
/// RIC-228: a deteccao do que e "tool propria" deixou de ser feita aqui por
/// comparacao de NOME de servidor (<c>orchestrator-database</c>, <c>workflow-api</c>)
/// e passou a ser a MESMA do gateway MCP — o marcador no comando do registro,
/// perguntado ao host. Antes, as duas deteccoes divergiam: o que o agente resolvia
/// em processo, o gateway tentava despachar para um transporte de terceiros e
/// falhava. Um consumidor via a tool funcionando e o outro via um erro de servidor
/// sem comando configurado.
/// </summary>
public class HybridAgentToolProvider : IAgentToolProvider
{
  /// <summary>Origem registrada na telemetria das tools proprias resolvidas dentro
  /// da execucao do agente, distinta da origem usada pelo gateway.</summary>
  private const string AgentNativeInvocationSource = "agent-native-csharp-tool";

  private const string StartTrackingToolName = "workflow_api_start_tracking";

  private static readonly IReadOnlyDictionary<string, string> EmptySchemas =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

  private readonly IAgentMcpToolCatalog _catalog;
  private readonly IMCPClient _mcpClient;
  private readonly INativeMcpToolHost _nativeHost;
  private readonly IMcpTransportClient _transportClient;
  private readonly IMcpServerRepository _serverRepository;
  private readonly IMcpCredentialResolver _credentials;
  private readonly ILogger<HybridAgentToolProvider> _logger;
  private readonly IAgentRepository? _agentRepository;
  private readonly ISubAgentInvoker? _subAgentInvoker;

  public HybridAgentToolProvider(
    IAgentMcpToolCatalog catalog,
    IMCPClient mcpClient,
    INativeMcpToolHost nativeHost,
    IMcpTransportClient transportClient,
    IMcpServerRepository serverRepository,
    IMcpCredentialResolver credentials,
    ILogger<HybridAgentToolProvider> logger,
    IAgentRepository? agentRepository = null,
    ISubAgentInvoker? subAgentInvoker = null)
  {
    _agentRepository = agentRepository;
    _subAgentInvoker = subAgentInvoker;
    _catalog = catalog;
    _mcpClient = mcpClient;
    _nativeHost = nativeHost;
    _transportClient = transportClient;
    _serverRepository = serverRepository;
    _credentials = credentials;
    _logger = logger;
  }

  public async Task<ProvidedAgentTools> CreateAsync(AgentExecutionRequest request, CancellationToken ct = default)
  {
    var catalog = await _catalog.ResolveAsync(request.Agent, request.ProjectId, ct);
    var subAgentTools = await CreateSubAgentToolsAsync(request, ct);
    if (catalog.Tools.Count == 0 && subAgentTools.Count == 0)
      return new ProvidedAgentTools(Array.Empty<AITool>());

    var providedTools = new ProvidedAgentTools();
    var tools = new List<AITool>(subAgentTools);

    var ownServers = await ResolveOwnServersAsync(catalog.Tools, ct);

    var ownEntries = catalog.Tools.Where(tool => ownServers.Contains(tool.ServerName)).ToList();
    var genericEntries = new List<ResolvedAgentMcpTool>();
    foreach (var group in ownEntries.GroupBy(t => t.ServerName))
    {
      var server = await _serverRepository.GetByNameAsync(group.Key, ct);
      if (!ProductDatabaseTools.IsEnvironmentServer(server?.Environment)
          && NativeMcpConnector.Key(server?.Command) is null)
      {
        genericEntries.AddRange(group);
        continue;
      }
      var serverContext = new NativeMcpServerContext(server!.Name, request.ProjectId ?? server.ProjectId, server.Environment, NativeMcpConnector.Key(server.Command), request.UserId?.Value);
      foreach (var entry in group)
      {
        var native = _nativeHost.ToolsFor(catalog.Profile ?? UserCapabilityProfile.Empty)
          .FirstOrDefault(t => t.Name == entry.RequestedToolName && NativeMcpConnector.BelongsTo(t, server.Command));
        if (native is null || !TryParseSchema(native.InputSchemaJson, out var schema)) continue;
        tools.Add(new NativeMcpAIFunction(entry.FunctionName, $"[{server.Name}] {native.Description}", schema,
          (arguments, token) => InvokeOwnNativeToolAsync(native.Name, arguments, request, providedTools, token, serverContext)));
      }
    }
    if (genericEntries.Count > 0)
      tools.AddRange(CreateOwnNativeTools(
        request, providedTools, catalog.Profile ?? UserCapabilityProfile.Empty, NativeToolsAssigned(genericEntries)));

    var mcpTools = catalog.Tools.Where(tool => !ownServers.Contains(tool.ServerName)).ToList();
    if (mcpTools.Count > 0)
    {
      var schemasByServer = await ResolveNativeSchemasAsync(mcpTools, request, ct);
      tools.AddRange(mcpTools.Select(tool => CreateMcpTool(tool, request, providedTools, schemasByServer)));
    }

    providedTools.SetTools(tools);
    return providedTools;
  }

  /// <summary>Nomes dos servidores do catalogo que sao o PROPRIO orquestrador. A
  /// pergunta e feita ao host, com o comando do registro — a mesma regra do gateway.
  /// Um servidor que nao existe mais no catalogo simplesmente nao entra no conjunto
  /// proprio e segue pelo caminho MCP, onde ja havia tratamento de falha.</summary>
  private async Task<HashSet<string>> ResolveOwnServersAsync(
    IReadOnlyCollection<ResolvedAgentMcpTool> catalogTools,
    CancellationToken ct)
  {
    var ownServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var serverName in catalogTools.Select(tool => tool.ServerName).Distinct(StringComparer.OrdinalIgnoreCase))
    {
      try
      {
        var server = await _serverRepository.GetByNameAsync(serverName, ct);
        if (_nativeHost.Owns(server?.Command))
          ownServers.Add(serverName);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        _logger.LogWarning(
          ex,
          "Failed to resolve MCP server '{Server}' while classifying own tools; it falls back to the MCP path.",
          serverName);
      }
    }

    return ownServers;
  }

  /// <summary>Tools proprias como <see cref="AIFunction"/> tipada: o schema vem do
  /// host (conhecido em tempo de compilacao, sem handshake) e a invocacao volta para
  /// o host.
  ///
  /// A exposicao e por SERVIDOR, nao tool a tool: basta o agente referenciar o
  /// servidor proprio para receber a superficie propria inteira. Esse ja era o
  /// contrato antes da RIC-228 — uma unica referencia a <c>workflow-api</c> injetava
  /// as sete tools de tracking, independentemente do nome da tool no vinculo. Trocar
  /// para um mapeamento 1:1 estreitaria em silencio o que os agentes de hoje
  /// recebem, porque os vinculos gravados apontam para nomes agregados.</summary>
  private const string SubAgentToolPrefix = "subagente_";

  private static readonly JsonElement SubAgentSchema = JsonDocument.Parse(
    """{"type":"object","properties":{"tarefa":{"type":"string","description":"O que o subagente deve fazer, com os dados que ele precisa (ISSUE, repositorios, arquivos, tipo da issue)."}},"required":["tarefa"]}""")
    .RootElement.Clone();

  /// <summary>
  /// Uma tool por subagente cadastrado no Portal para o agente do passo (<c>subagente_devops</c>,
  /// por exemplo): o agente delega a tarefa e recebe a resposta. Subagente chamado por outro agente
  /// nao recebe essas tools (um nivel so). Fora da Mesa Redonda, que conduz os proprios
  /// participantes.
  /// </summary>
  private async Task<IReadOnlyList<AITool>> CreateSubAgentToolsAsync(AgentExecutionRequest request, CancellationToken ct)
  {
    if (_agentRepository is null || _subAgentInvoker is null
        || request.SubAgentDepth >= SubAgentInvoker.MaxDepth
        || request.Agent.SubAgentIds.Count == 0
        || request.Step.StepType == Domain.Enums.EStepType.GroupChat)
      return Array.Empty<AITool>();

    var tools = new List<AITool>();
    foreach (var subAgentId in request.Agent.SubAgentIds)
    {
      var subAgent = await _agentRepository.GetByIdAsync(subAgentId, ct);
      if (subAgent is null || !subAgent.IsActive)
        continue;

      var name = SubAgentToolPrefix + ToolSafe(subAgent.DisplayName ?? subAgent.Name);
      var description =
        $"Delega uma tarefa ao subagente {subAgent.DisplayName} ({subAgent.Name}) e devolve a resposta dele. "
        + Truncate(subAgent.Description, 400);
      var target = subAgent;
      tools.Add(new NativeMcpAIFunction(
        name,
        description,
        SubAgentSchema,
        async (arguments, token) =>
        {
          var task = arguments.TryGetValue("tarefa", out var value) ? value?.ToString() : null;
          if (string.IsNullOrWhiteSpace(task) && arguments.TryGetValue("argumentsJson", out var raw) && raw is not null)
            task = McpToolArgumentsParser.Parse(raw.ToString()!).TryGetValue("tarefa", out var parsed) ? parsed?.ToString() : null;
          return await _subAgentInvoker.InvokeAsync(request, target, task ?? string.Empty, token);
        }));
    }

    return tools;
  }

  private static string ToolSafe(string value)
    => new string(value.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) && ch < 128 ? ch : '_').ToArray()).Trim('_');

  private static string Truncate(string? value, int max)
  {
    var text = System.Text.RegularExpressions.Regex.Replace(value ?? string.Empty, @"\s+", " ").Trim();
    return text.Length <= max ? text : text[..max] + "...";
  }

  /// <summary>
  /// Quais tools proprias o agente recebe. Agente com tools atribuidas direto (tela de Tools)
  /// recebe so as atribuidas e as das suas skills: e assim que o banco do produto fica restrito ao
  /// Arquiteto e ao Backend. Agente que so tem skill apontando para o servidor proprio segue
  /// recebendo a superficie inteira (null = sem corte), como antes.
  /// </summary>
  private static HashSet<string>? NativeToolsAssigned(IReadOnlyCollection<ResolvedAgentMcpTool> ownEntries)
    => ownEntries.Any(tool => tool.Skill is null)
      ? new HashSet<string>(ownEntries.Select(tool => tool.RequestedToolName), StringComparer.OrdinalIgnoreCase)
      : null;

  private IReadOnlyList<AITool> CreateOwnNativeTools(
    AgentExecutionRequest request,
    ProvidedAgentTools sink,
    UserCapabilityProfile profile,
    IReadOnlySet<string>? onlyThese = null)
  {
    var tools = new List<AITool>();

    foreach (var native in _nativeHost.ToolsFor(profile))
    {
      if (native.ConnectorKey is not null) continue;
      if (onlyThese is not null && !onlyThese.Contains(native.Name))
        continue;

      if (!TryParseSchema(native.InputSchemaJson, out var schema))
      {
        _logger.LogWarning(
          "Native tool '{Tool}' declares an invalid JSON Schema and was skipped.",
          native.Name);
        continue;
      }

      var nativeName = native.Name;

      tools.Add(new NativeMcpAIFunction(
        nativeName,
        native.Description,
        schema,
        (arguments, token) => InvokeOwnNativeToolAsync(nativeName, arguments, request, sink, token)));
    }

    return tools;
  }

  private async ValueTask<object?> InvokeOwnNativeToolAsync(
    string toolName,
    AIFunctionArguments arguments,
    AgentExecutionRequest request,
    ProvidedAgentTools sink,
    CancellationToken ct,
    NativeMcpServerContext? server = null)
  {
    var parameters = ConvertArguments(arguments);
    ApplyExecutionContextDefaults(toolName, parameters, request);

    var result = await _nativeHost.InvokeAsync(toolName, parameters, ct, server);

    sink.Record(result with
    {
      ServerName = server?.Name ?? "native",
      InvocationSource = AgentNativeInvocationSource
    });

    return result.Success
      ? result.Output
      : result.Error ?? $"Native tool '{toolName}' failed.";
  }

  /// <summary>O conjunto proprio e context-free para poder servir tambem o gateway,
  /// que nao tem execucao em andamento. Aqui, onde HA contexto, os valores da
  /// execucao entram como PADRAO dos argumentos que o modelo nao informou — foi assim
  /// que a versao anterior se comportava, e perder isso mudaria o retorno do
  /// start_tracking sem ninguem perceber.</summary>
  private static void ApplyExecutionContextDefaults(
    string toolName,
    Dictionary<string, object> parameters,
    AgentExecutionRequest request)
  {
    if (!toolName.Equals(StartTrackingToolName, StringComparison.OrdinalIgnoreCase))
      return;

    if (IsMissing(parameters, "executionId") && request.ExecutionId is { } executionId)
      parameters["executionId"] = executionId.ToString();

    if (IsMissing(parameters, "context") && !string.IsNullOrWhiteSpace(request.ActivityContext))
      parameters["context"] = request.ActivityContext;

    if (IsMissing(parameters, "userId") && request.UserId is { } userId)
      parameters["userId"] = userId.Value.ToString();

    if (IsMissing(parameters, "projects") && request.Projects.Any())
      parameters["projects"] = string.Join(',', request.Projects);
  }

  private static bool IsMissing(Dictionary<string, object> parameters, string key)
    => !parameters.TryGetValue(key, out var value)
       || value is null
       || string.IsNullOrWhiteSpace(value.ToString());

  /// <summary>
  /// Descobre o JSON Schema nativo das tools de cada servidor MCP citado no catalogo
  /// (um handshake por servidor, memoizado por nome). Falha de um servidor nao derruba
  /// o build do agente: aquele servidor devolve schemas vazios e suas tools caem no
  /// wrapper generico. Servidor que pede token do usuario sobe com o token lido do banco para
  /// o usuario da execucao; sem token nao sobe (o azure-devops ficaria no login interativo).
  /// </summary>
  private async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> ResolveNativeSchemasAsync(
    IReadOnlyCollection<ResolvedAgentMcpTool> mcpTools,
    AgentExecutionRequest request,
    CancellationToken ct)
  {
    var byServer = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

    foreach (var serverName in mcpTools.Select(tool => tool.ServerName).Distinct(StringComparer.OrdinalIgnoreCase))
      byServer[serverName] = await FetchServerSchemasAsync(serverName, request, ct);

    return byServer;
  }

  private async Task<IReadOnlyDictionary<string, string>> FetchServerSchemasAsync(
    string serverName,
    AgentExecutionRequest request,
    CancellationToken ct)
  {
    try
    {
      var server = await _serverRepository.GetByNameAsync(serverName, ct);
      if (server is null || !server.IsActive)
        return EmptySchemas;

      string? apiKey = null;
      if (server.RequiresUserToken)
      {
        if (request.UserId is null)
          return EmptySchemas;

        var resolution = await _credentials.ResolveAsync(request.UserId.Value, server, request.ProjectId, ct);
        if (resolution.Credential is null)
          return EmptySchemas;

        apiKey = resolution.Credential.Token;
      }

      var discovered = await _transportClient.ListToolsAsync(server, apiKey, ct);

      return discovered
        .Where(tool => !string.IsNullOrWhiteSpace(tool.InputSchemaJson))
        .GroupBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.First().InputSchemaJson!, StringComparer.OrdinalIgnoreCase);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(
        ex,
        "Failed to fetch native MCP schemas for server '{Server}'; its tools fall back to the generic wrapper.",
        serverName);
      return EmptySchemas;
    }
  }

  private AITool CreateMcpTool(
    ResolvedAgentMcpTool tool,
    AgentExecutionRequest request,
    ProvidedAgentTools sink,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> schemasByServer)
  {
    if (schemasByServer.TryGetValue(tool.ServerName, out var serverSchemas) &&
        serverSchemas.TryGetValue(tool.RequestedToolName, out var schemaJson) &&
        TryParseSchema(schemaJson, out var schema))
    {
      return new NativeMcpAIFunction(
        tool.FunctionName,
        tool.Description,
        schema,
        (arguments, token) => InvokeNativeMcpToolAsync(tool, arguments, request, sink, token));
    }

    return CreateGenericMcpTool(tool, request, sink);
  }

  private AIFunction CreateGenericMcpTool(
    ResolvedAgentMcpTool tool,
    AgentExecutionRequest request,
    ProvidedAgentTools sink)
  {
    return AIFunctionFactory.Create(
      async (string? argumentsJson, CancellationToken token) => await InvokeGenericMcpToolAsync(tool, argumentsJson, request, sink, token),
      tool.FunctionName,
      tool.Description);
  }

  private async ValueTask<object?> InvokeNativeMcpToolAsync(
    ResolvedAgentMcpTool tool,
    AIFunctionArguments arguments,
    AgentExecutionRequest request,
    ProvidedAgentTools sink,
    CancellationToken ct)
  {
    var parameters = ConvertArguments(arguments);
    return await InvokeResolvedToolAsync(tool, parameters, request, sink, ct);
  }

  private async Task<string> InvokeGenericMcpToolAsync(
    ResolvedAgentMcpTool tool,
    string? argumentsJson,
    AgentExecutionRequest request,
    ProvidedAgentTools sink,
    CancellationToken ct)
  {
    Dictionary<string, object> parameters;

    try
    {
      parameters = McpToolArgumentsParser.Parse(argumentsJson);
    }
    catch (Exception ex)
    {
      var invalidArguments = new MCPToolResult(
        false,
        string.Empty,
        $"Invalid MCP tool arguments for '{tool.RequestedToolName}': {ex.Message}",
        tool.ServerName,
        tool.RequestedToolName,
        MCPToolAccessModeResolver.Resolve(tool.Skill?.Name, tool.RequestedToolName),
        DateTime.UtcNow,
        DateTime.UtcNow,
        InvocationSource: "agent-native-tool");

      sink.Record(invalidArguments);
      return invalidArguments.Error!;
    }

    return await InvokeResolvedToolAsync(tool, parameters, request, sink, ct);
  }

  private async Task<string> InvokeResolvedToolAsync(
    ResolvedAgentMcpTool tool,
    Dictionary<string, object> parameters,
    AgentExecutionRequest request,
    ProvidedAgentTools sink,
    CancellationToken ct)
  {
    var result = await _mcpClient.InvokeToolAsync(
      tool.RequestedToolName,
      parameters,
      ct,
      new MCPInvocationContext(
        UserId: request.UserId,
        ExecutionId: request.ExecutionId,
        AgentName: request.Agent.Name,
        StepOrder: request.Step.Order,
        InvocationSource: "agent-native-tool",
        AllowWrite: request.Workspace is not null,
        Iteration: 0,
        AllowedTools: request.AllowedTools,
        AllowedServers: request.AllowedServers));

    sink.Record(result);

    return result.Success
      ? result.Output
      : result.Error ?? $"MCP tool '{tool.RequestedToolName}' failed.";
  }

  private static bool TryParseSchema(string schemaJson, out JsonElement schema)
  {
    try
    {
      using var document = JsonDocument.Parse(schemaJson);
      if (document.RootElement.ValueKind != JsonValueKind.Object)
      {
        schema = default;
        return false;
      }

      schema = document.RootElement.Clone();
      return true;
    }
    catch (JsonException)
    {
      schema = default;
      return false;
    }
  }

  private static Dictionary<string, object> ConvertArguments(AIFunctionArguments arguments)
  {
    var parameters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    foreach (var (name, value) in arguments)
      parameters[name] = ConvertArgumentValue(value);

    return parameters;
  }

  private static object ConvertArgumentValue(object? value)
  {
    return value switch
    {
      null => string.Empty,
      JsonElement element => McpToolArgumentsParser.ConvertValue(element),
      _ => value
    };
  }
}
