using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using PeopleBudget.Orchestrator.Application.Services.Mcp;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Mcp;

/// <summary>Cobre o gateway MCP (RIC-190 fase 2): agregacao dinamica do catalogo
/// (so ativos, so tools habilitadas, nomes prefixados, schema nativo com
/// fallback) e roteamento da invocacao pelo pipeline IMCPClient com contexto de
/// usuario, origem mcp-gateway e AllowedServers restrito ao prefixo. Desde a
/// RIC-205 cobre tambem o curto-circuito em processo do servidor proprio e o
/// corte por escopo de projeto.</summary>
public class McpGatewayServiceTests
{
  private const string NativeCommand = "{ORCHESTRATOR_NATIVE}";

  [Fact]
  public async Task QualifiedConnectorsExposeOnlyTheirToolsAndKeepContextOnInvocation()
  {
    var command = NativeMcpConnector.Command("linear");
    var server = McpServerAggregate.Create("linear", "StreamableHttp", command, "/mcp");
    HaveServers(server);
    _nativeTools.Owns(command).Returns(true);
    _nativeTools.Tools.Returns([
      new NativeMcpTool("get_issue", "Linear", "{\"type\":\"object\"}", ConnectorKey: "linear"),
      new NativeMcpTool("get_metadata", "Figma", "{\"type\":\"object\"}", ConnectorKey: "figma"),
      new NativeMcpTool("jira_get_issue", "Jira", "{\"type\":\"object\"}")]);
    _nativeTools.InvokeAsync("get_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>()).Returns(new MCPToolResult(true, "{}"));
    Assert.Equal("linear__get_issue", Assert.Single(await NewService().ListToolsAsync()).Name);
    Assert.True((await NewService().InvokeAsync("linear__get_issue", [], Guid.NewGuid())).Success);
    Assert.False((await NewService().InvokeAsync("linear__get_metadata", [], Guid.NewGuid())).Success);
    await _nativeTools.Received(1).InvokeAsync("get_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Is<NativeMcpServerContext?>(s => s != null && s.ConnectorKey == "linear"));
    await _transport.DidNotReceiveWithAnyArgs().ListToolsAsync(default!, default, default);
  }

  private readonly IMcpServerRepository _repo = Substitute.For<IMcpServerRepository>();
  private readonly IMcpTransportClient _transport = Substitute.For<IMcpTransportClient>();
  private readonly IMCPClient _mcpClient = Substitute.For<IMCPClient>();
  private readonly ISecretProtector _secrets = Substitute.For<ISecretProtector>();
  private readonly INativeMcpToolHost _nativeTools = Substitute.For<INativeMcpToolHost>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserCapabilityProfileResolver _profiles = Substitute.For<IUserCapabilityProfileResolver>();
  private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
  private readonly ILogger<McpGatewayService> _logger = Substitute.For<ILogger<McpGatewayService>>();

  public McpGatewayServiceTests()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    _nativeTools.Owns(Arg.Any<string?>()).Returns(false);
    _nativeTools.Tools.Returns(Array.Empty<NativeMcpTool>());
    _nativeTools.ToolsFor(Arg.Any<UserCapabilityProfile>()).Returns(_ => _nativeTools.Tools);
  }

  private McpGatewayService NewService()
    => new(_repo, _transport, _mcpClient, _secrets, _nativeTools, _currentUser, _profiles, _audit, _logger);

  private void HaveServers(params McpServerAggregate[] servers)
    => _repo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(servers.ToList());

  [Fact]
  public async Task ListTools_AggregatesActiveServersEnabledToolsWithPrefixAndNativeSchema()
  {
    var linear = McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp");
    linear.AddTool("get_issue", "Busca uma issue");
    linear.AddTool("desligada", "Nao deve aparecer", isEnabled: false);
    var inactive = McpServerAggregate.Create("figma", "StreamableHttp", null, "https://x", isActive: false);
    inactive.AddTool("get_screenshot", "Nao deve aparecer");
    _repo.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<McpServerAggregate> { linear, inactive });
    _transport.ListToolsAsync(linear, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new List<McpDiscoveredTool>
      {
        new("get_issue", "Busca uma issue", """{"type":"object","properties":{"id":{"type":"string"}}}"""),
      });

    var tools = await NewService().ListToolsAsync();

    var tool = Assert.Single(tools);
    Assert.Equal("linear__get_issue", tool.Name);
    Assert.Equal("Busca uma issue", tool.Description);
    Assert.Contains("properties", tool.InputSchemaJson);
  }

  /// <summary>O schema de um servidor de terceiros vem do cache nas listagens seguintes: refazer o
  /// handshake a cada tools/list fazia a listagem passar de 20s e o harness desistir.</summary>
  [Fact]
  public async Task ListTools_ReusaOSchemaDoHandshakeEntreListagens()
  {
    var linear = McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp");
    linear.AddTool("get_issue", "Busca uma issue");
    HaveServers(linear);
    _transport.ListToolsAsync(linear, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new List<McpDiscoveredTool>
      {
        new("get_issue", "Busca uma issue", """{"type":"object","properties":{"id":{"type":"string"}}}"""),
      });

    await NewService().ListToolsAsync();
    var tools = await NewService().ListToolsAsync();

    Assert.Contains("properties", Assert.Single(tools).InputSchemaJson);
    await _transport.Received(1).ListToolsAsync(linear, Arg.Any<string?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ListTools_WhenHandshakeFails_FallsBackToCatalogWithoutSchema()
  {
    var linear = McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp");
    linear.AddTool("get_issue", "Busca uma issue");
    _repo.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<McpServerAggregate> { linear });
    _transport.ListToolsAsync(Arg.Any<McpServerAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns<IReadOnlyList<McpDiscoveredTool>>(_ => throw new InvalidOperationException("offline"));

    var tools = await NewService().ListToolsAsync();

    var tool = Assert.Single(tools);
    Assert.Equal("linear__get_issue", tool.Name);
    Assert.Null(tool.InputSchemaJson);
  }

  [Fact]
  public async Task Invoke_RoutesUnprefixedToolConstrainedToServerWithUserContext()
  {
    var linear = McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp");
    HaveServers(linear);
    var userId = Guid.NewGuid();
    MCPInvocationContext? captured = null;
    _mcpClient.InvokeToolAsync(
        Arg.Any<string>(),
        Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(),
        Arg.Do<MCPInvocationContext?>(ctx => captured = ctx))
      .Returns(new MCPToolResult(true, "ok", null));

    var result = await NewService().InvokeAsync(
      "linear__get_issue",
      new Dictionary<string, object> { ["id"] = "RIC-190" },
      userId);

    Assert.True(result.Success);
    Assert.Equal("ok", result.Output);
    await _mcpClient.Received(1).InvokeToolAsync(
      "get_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>());
    Assert.NotNull(captured);
    Assert.Equal(new UserId(userId), captured!.UserId);
    Assert.Equal("mcp-gateway", captured.InvocationSource);
    Assert.True(captured.AllowWrite);
    Assert.Equal(new[] { "linear" }, captured.AllowedServers);
  }

  [Theory]
  [InlineData("sem_separador")]
  [InlineData("__tool_sem_servidor")]
  [InlineData("servidor__")]
  [InlineData("")]
  public async Task Invoke_InvalidGatewayName_ReturnsErrorWithoutCallingPipeline(string gatewayToolName)
  {
    var result = await NewService().InvokeAsync(gatewayToolName, new Dictionary<string, object>(), null);

    Assert.False(result.Success);
    Assert.Contains("gateway", result.Error);
    await _mcpClient.DidNotReceiveWithAnyArgs()
      .InvokeToolAsync(default!, default!, default, default);
  }

  [Fact]
  public async Task Invoke_PipelineFailure_PassesErrorThrough()
  {
    HaveServers(McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp"));
    _mcpClient.InvokeToolAsync(
        Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(false, string.Empty, "MCP server 'linear' is not active."));

    var result = await NewService().InvokeAsync("linear__get_issue", new Dictionary<string, object>(), null);

    Assert.False(result.Success);
    Assert.Equal("MCP server 'linear' is not active.", result.Error);
  }

  /// <summary>RIC-205: o servidor PROPRIO (marcado pelo token {ORCHESTRATOR_NATIVE} no comando)
  /// e listado sem handshake — antes ate o tools/list lancava um processo filho.</summary>
  [Fact]
  public async Task ListTools_NativeServer_UsesInProcessSchemasWithoutHandshake()
  {
    var own = McpServerAggregate.Create("jira", "stdio", NativeCommand, null);
    own.AddTool("jira_get_issue", "Busca uma issue do Jira");
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.Tools.Returns([new NativeMcpTool("jira_get_issue", "Busca uma issue do Jira", """{"type":"object"}""")]);

    var tools = await NewService().ListToolsAsync();

    var tool = Assert.Single(tools);
    Assert.Equal("jira__jira_get_issue", tool.Name);
    Assert.Equal("""{"type":"object"}""", tool.InputSchemaJson);
    await _transport.DidNotReceiveWithAnyArgs().ListToolsAsync(default!, default, default);
  }

  /// <summary>Paridade Portal x harness: o MAF entrega toda tool propria do host; o gateway so
  /// anunciava as do cadastro, e tool nova ficava invisivel no harness ate alguem semear. Tool do host
  /// fora do cadastro agora aparece e executa; a que o admin desligou continua fora.</summary>
  [Fact]
  public async Task NativeServer_AnunciaEExecutaToolDoHostForaDoCadastro_MasNaoADesligada()
  {
    var own = McpServerAggregate.Create("orchestrator", "stdio", NativeCommand, null);
    own.AddTool("jira_get_issue", "Busca uma issue do Jira");
    own.AddTool("jira_create_issue", "Cria issue", isEnabled: false);
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.Tools.Returns([
      new NativeMcpTool("jira_get_issue", "Busca uma issue do Jira", """{"type":"object"}"""),
      new NativeMcpTool("jira_create_issue", "Cria issue", """{"type":"object"}"""),
      new NativeMcpTool("jira_update_issue", "Atualiza a descricao", """{"type":"object","required":["issueKey"]}"""),
    ]);
    _nativeTools.InvokeAsync("jira_update_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>())
      .Returns(new MCPToolResult(true, """{"done":true}"""));

    var names = (await NewService().ListToolsAsync()).Select(t => t.Name).ToList();
    var result = await NewService().InvokeAsync("orchestrator__jira_update_issue", new Dictionary<string, object>(), Guid.NewGuid());
    var disabled = await NewService().InvokeAsync("orchestrator__jira_create_issue", new Dictionary<string, object>(), Guid.NewGuid());

    Assert.Equal(["orchestrator__jira_get_issue", "orchestrator__jira_update_issue"], names);
    Assert.True(result.Success);
    Assert.False(disabled.Success);
  }

  /// <summary>RIC-205: a invocacao do servidor proprio resolve em processo, sem
  /// passar pelo pipeline que lanca o processo filho.</summary>
  [Fact]
  public async Task Invoke_NativeServer_ResolvesInProcessWithoutPipeline()
  {
    var own = McpServerAggregate.Create("jira", "stdio", NativeCommand, null);
    own.AddTool("jira_get_issue", "Busca uma issue do Jira");
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.InvokeAsync("jira_get_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>())
      .Returns(new MCPToolResult(true, """{"key":"RIC-205"}"""));

    var result = await NewService().InvokeAsync(
      "jira__jira_get_issue",
      new Dictionary<string, object> { ["issueKey"] = "RIC-205" },
      Guid.NewGuid());

    Assert.True(result.Success);
    Assert.Contains("RIC-205", result.Output);
    await _nativeTools.Received(1).InvokeAsync(
      "jira_get_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>());
    await _mcpClient.DidNotReceiveWithAnyArgs().InvokeToolAsync(default!, default!, default, default);
  }

  /// <summary>RIC-205: o gateway nao aplicava ProjectScope — qualquer usuario
  /// autenticado via o catalogo inteiro. Servidor de outro projeto some da lista.</summary>
  [Fact]
  public async Task ListTools_OmitsServersOutsideTheUserProjectScope()
  {
    var mine = McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp");
    var projectId = Guid.NewGuid();
    mine.AssignProject(projectId, Guid.NewGuid());
    mine.AddTool("get_issue", "Busca uma issue");

    var other = McpServerAggregate.Create("figma", "StreamableHttp", null, "https://figma");
    other.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    other.AddTool("get_screenshot", "Nao deve aparecer");

    HaveServers(mine, other);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of([projectId]));

    var tools = await NewService().ListToolsAsync();

    var tool = Assert.Single(tools);
    Assert.Equal("linear__get_issue", tool.Name);
  }

  /// <summary>Fora do escopo, a invocacao e negada ANTES do pipeline: o nome do
  /// servidor e adivinhavel, entao o corte tem de valer tambem no call.</summary>
  [Fact]
  public async Task Invoke_ServerOutsideScope_IsDeniedWithoutCallingPipeline()
  {
    var other = McpServerAggregate.Create("figma", "StreamableHttp", null, "https://figma");
    other.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    HaveServers(other);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of([Guid.NewGuid()]));

    var result = await NewService().InvokeAsync("figma__get_screenshot", new Dictionary<string, object>(), null);

    Assert.False(result.Success);
    Assert.Contains("nao esta disponivel", result.Error);
    await _mcpClient.DidNotReceiveWithAnyArgs().InvokeToolAsync(default!, default!, default, default);
  }

  /// <summary>RIC-207. O ponto do teste nao e o relogio: e que um servidor podre
  /// nao contamine os vizinhos. Antes, o handshake era serial e sem teto, entao
  /// um servidor que nunca responde travava a listagem INTEIRA — e todo cliente
  /// MCP faz tools/list no handshake.</summary>
  [Fact]
  public async Task ListTools_SlowServerTimesOutAlone_AndDoesNotHoldBackTheOthers()
  {
    var travado = McpServerAggregate.Create("travado", "StreamableHttp", null, "https://lento");
    travado.AddTool("nunca_responde", "Tool do servidor lento");
    var saudavel = McpServerAggregate.Create("saudavel", "StreamableHttp", null, "https://ok");
    saudavel.AddTool("responde", "Tool do servidor saudavel");
    HaveServers(travado, saudavel);

    _transport.ListToolsAsync(travado, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(call => NeverRespondsAsync(call.Arg<CancellationToken>()));
    _transport.ListToolsAsync(saudavel, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new List<McpDiscoveredTool>
      {
        new("responde", "Tool do servidor saudavel", """{"type":"object"}"""),
      });

    var service = new McpGatewayService(
      _repo, _transport, _mcpClient, _secrets, _nativeTools, _currentUser, _profiles, _audit, _logger,
      TimeSpan.FromMilliseconds(150));

    var tools = await service.ListToolsAsync();

    Assert.Equal(2, tools.Count);
    Assert.Equal("""{"type":"object"}""", tools.Single(t => t.Name == "saudavel__responde").InputSchemaJson);
    Assert.Null(tools.Single(t => t.Name == "travado__nunca_responde").InputSchemaJson);
  }

  /// <summary>RIC-207. Prova a concorrencia por ENCONTRO, nao por cronometro: cada
  /// handshake so retorna depois que os tres estao simultaneamente em voo. Em serie
  /// o primeiro nunca encontraria os outros e o encontro jamais se completaria.
  /// Medir tempo de parede aqui seria flaky — a suite roda em paralelo e o mesmo
  /// teste marcou 765ms sob carga contra 200ms isolado.</summary>
  [Fact]
  public async Task ListTools_RunsHandshakesConcurrently()
  {
    const int ServerCount = 3;
    var servers = Enumerable.Range(1, ServerCount).Select(n =>
    {
      var server = McpServerAggregate.Create($"servidor{n}", "StreamableHttp", null, $"https://s{n}");
      server.AddTool($"tool{n}", $"Tool {n}");
      return server;
    }).ToArray();
    HaveServers(servers);

    var inFlight = new StrongBox<int>(0);
    var allInFlight = new TaskCompletionSource();

    foreach (var server in servers)
    {
      _transport.ListToolsAsync(server, Arg.Any<string?>(), Arg.Any<CancellationToken>())
        .Returns(call => MeetsTheOthersAsync(inFlight, allInFlight, ServerCount, call.Arg<CancellationToken>()));
    }

    var tools = await NewService().ListToolsAsync();

    Assert.Equal(ServerCount, tools.Count);
    Assert.True(
      allInFlight.Task.IsCompletedSuccessfully,
      "os handshakes nunca estiveram em voo ao mesmo tempo: o gateway voltou a percorrer os servidores em serie");
  }

  /// <summary>RIC-207. Estouro do ORCAMENTO degrada; cancelamento do CHAMADOR
  /// propaga. Confundir os dois transformaria um cliente que desistiu em uma
  /// listagem silenciosamente incompleta.</summary>
  [Fact]
  public async Task ListTools_PropagatesCallerCancellation_InsteadOfDegrading()
  {
    var server = McpServerAggregate.Create("qualquer", "StreamableHttp", null, "https://x");
    server.AddTool("tool", "Tool");
    HaveServers(server);

    using var caller = new CancellationTokenSource();
    _transport.ListToolsAsync(server, Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(call => CancelsThenWaitsAsync(caller, call.Arg<CancellationToken>()));

    await Assert.ThrowsAnyAsync<OperationCanceledException>(
      () => NewService().ListToolsAsync(caller.Token));
  }

  private static async Task<IReadOnlyList<McpDiscoveredTool>> NeverRespondsAsync(CancellationToken ct)
  {
    await Task.Delay(Timeout.Infinite, ct);
    return new List<McpDiscoveredTool>();
  }

  private static async Task<IReadOnlyList<McpDiscoveredTool>> RespondsAfterAsync(TimeSpan delay, CancellationToken ct)
  {
    await Task.Delay(delay, ct);
    return new List<McpDiscoveredTool>();
  }

  private static async Task<IReadOnlyList<McpDiscoveredTool>> CancelsThenWaitsAsync(
    CancellationTokenSource caller,
    CancellationToken ct)
  {
    await caller.CancelAsync();
    await Task.Delay(Timeout.Infinite, ct);
    return new List<McpDiscoveredTool>();
  }

  /// <summary>Bloqueia ate que <paramref name="expected"/> chamadas estejam em voo
  /// simultaneamente. O timeout existe so para o teste FALHAR rapido no caso serial,
  /// em vez de travar; o gateway engole a excecao e cai no schema permissivo.</summary>
  private static async Task<IReadOnlyList<McpDiscoveredTool>> MeetsTheOthersAsync(
    StrongBox<int> inFlight,
    TaskCompletionSource allInFlight,
    int expected,
    CancellationToken ct)
  {
    if (Interlocked.Increment(ref inFlight.Value) >= expected)
      allInFlight.TrySetResult();

    await allInFlight.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
    return new List<McpDiscoveredTool>();
  }

  /// <summary>RIC-228: as tools de leitura de banco e de tracking passaram a ser
  /// servidas pelo mesmo host em processo do Jira. Antes elas viviam em linhas de
  /// catalogo sem comando, o gateway nao as reconhecia como proprias e a chamada
  /// descia para o transporte de terceiros, falhando com "has no command
  /// configured" — a tool aparecia no tools/list e quebrava no tools/call.</summary>
  [Fact]
  public async Task Invoke_OwnServerDatabaseTool_ResolvesInProcess_WithoutTouchingMcpClient()
  {
    var own = McpServerAggregate.Create("orchestrator", "stdio", NativeCommand);
    own.AddTool("orchestrator_db_read_find", "Consulta documentos");
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools
      .InvokeAsync("orchestrator_db_read_find", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>())
      .Returns(new MCPToolResult(true, """{"operation":"find","count":2}""", ToolName: "orchestrator_db_read_find"));

    var result = await NewService().InvokeAsync(
      "orchestrator__orchestrator_db_read_find",
      new Dictionary<string, object> { ["collection"] = "mcp_servers" },
      Guid.NewGuid());

    Assert.True(result.Success);
    Assert.Contains("\"count\":2", result.Output);
    await _mcpClient.DidNotReceive().InvokeToolAsync(
      Arg.Any<string>(),
      Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(),
      Arg.Any<MCPInvocationContext>());
  }

  [Fact]
  public async Task Invoke_OwnServerWorkflowTool_ResolvesInProcess()
  {
    var own = McpServerAggregate.Create("orchestrator", "stdio", NativeCommand);
    own.AddTool("workflow_api_get_execution", "Busca execucao");
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools
      .InvokeAsync("workflow_api_get_execution", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>())
      .Returns(new MCPToolResult(true, """{"id":"exec-1"}""", ToolName: "workflow_api_get_execution"));

    var result = await NewService().InvokeAsync(
      "orchestrator__workflow_api_get_execution",
      new Dictionary<string, object> { ["executionId"] = "exec-1" },
      Guid.NewGuid());

    Assert.True(result.Success);
    Assert.Contains("exec-1", result.Output);
  }

  /// <summary>O schema das tools proprias vem do host, sem handshake: elas sao
  /// conhecidas em tempo de compilacao. Sem isso, cairiam no schema permissivo
  /// <c>{"type":"object"}</c> e o modelo nao veria parametro nenhum.</summary>
  [Fact]
  public async Task ListTools_OwnServer_TakesSchemasFromHostWithoutHandshake()
  {
    var own = McpServerAggregate.Create("orchestrator", "stdio", NativeCommand);
    own.AddTool("orchestrator_db_read_find", "Consulta documentos");
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.Tools.Returns(new List<NativeMcpTool>
    {
      new(
        "orchestrator_db_read_find",
        "Consulta documentos",
        """{"type":"object","properties":{"collection":{"type":"string"}},"required":["collection"]}""")
    });

    var tools = await NewService().ListToolsAsync();

    var tool = Assert.Single(tools);
    Assert.Equal("orchestrator__orchestrator_db_read_find", tool.Name);
    Assert.Contains("collection", tool.InputSchemaJson);
    await _transport.DidNotReceive().ListToolsAsync(
      Arg.Any<McpServerAggregate>(),
      Arg.Any<string?>(),
      Arg.Any<CancellationToken>());
  }

  private void CallerOnProject(params string[] capabilities)
  {
    var userId = Guid.NewGuid();
    var projectId = Guid.NewGuid();
    _currentUser.UserId.Returns(userId);
    _currentUser.ActiveProjectId.Returns(projectId);
    _profiles.ResolveAsync(userId, projectId, Arg.Any<CancellationToken>())
      .Returns(UserCapabilityProfile.FromCapabilities(capabilities));
  }

  /// <summary>Varios servidores servem as mesmas tools em processo (o proprio e os de banco por
  /// ambiente). O host precisa saber por qual deles a chamada veio: e o que decide projeto e
  /// ambiente da leitura.</summary>
  [Fact]
  public async Task Invoke_NativeServer_PassesTheCalledServerToTheHost()
  {
    var projectId = Guid.NewGuid();
    var prod = McpServerAggregate.Create(
      "mongodb-prod", "stdio", NativeCommand,
      environment: new Dictionary<string, string> { ["PRODUCT_DB_ENVIRONMENT"] = "prod" });
    prod.AssignProject(projectId, Guid.NewGuid());
    prod.AddTool("product_db_count", "Conta documentos");
    HaveServers(prod);
    _nativeTools.Owns(NativeCommand).Returns(true);
    NativeMcpServerContext? received = null;
    _nativeTools
      .InvokeAsync("product_db_count", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(),
        Arg.Do<NativeMcpServerContext?>(c => received = c))
      .Returns(new MCPToolResult(true, "{}"));

    var result = await NewService().InvokeAsync("mongodb-prod__product_db_count", [], Guid.NewGuid());

    Assert.True(result.Success);
    Assert.Equal("mongodb-prod", received!.Name);
    Assert.Equal(projectId, received.ProjectId);
    Assert.Equal("prod", received.Variable("PRODUCT_DB_ENVIRONMENT"));
  }

  /// <summary>O caminho nativo aceitava qualquer tool em processo por qualquer servidor com o
  /// marcador: o servidor de banco de producao respondia uma tool de Jira. So passa o que o
  /// cadastro do servidor lista.</summary>
  [Fact]
  public async Task Invoke_NativeServer_RejectsToolNotRegisteredOnThatServer()
  {
    var own = McpServerAggregate.Create("mongodb-prod", "stdio", NativeCommand);
    own.AddTool("product_db_count", "Conta documentos");
    HaveServers(own);
    _nativeTools.Owns(NativeCommand).Returns(true);

    var result = await NewService().InvokeAsync("mongodb-prod__jira_create_comment", [], Guid.NewGuid());

    Assert.False(result.Success);
    Assert.Contains("nao esta cadastrada", result.Error);
    await _nativeTools.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default!, default, default);
  }

  /// <summary>Servidor de banco por ambiente so serve tool de banco, mesmo que o cadastro dele traga
  /// outra (foi o que a M041 fez): nao anuncia e nao executa.</summary>
  [Fact]
  public async Task DatabaseEnvironmentServer_NeverServesAJiraTool()
  {
    var prod = McpServerAggregate.Create(
      "mongodb-prod", "stdio", NativeCommand,
      environment: new Dictionary<string, string> { ["PRODUCT_DB_ENVIRONMENT"] = "prod" });
    prod.AddTool("product_db_count", "Conta documentos");
    prod.AddTool("jira_download_attachments", "Cadastrada por engano");
    HaveServers(prod);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.Tools.Returns(new List<NativeMcpTool>());

    var names = (await NewService().ListToolsAsync()).Select(t => t.Name).ToList();
    var call = await NewService().InvokeAsync("mongodb-prod__jira_download_attachments", [], Guid.NewGuid());

    Assert.Equal(["mongodb-prod__product_db_count"], names);
    Assert.False(call.Success);
    await _nativeTools.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default!, default, default);
  }

  private static McpServerAggregate LinearServer()
  {
    var linear = McpServerAggregate.Create("linear", "StreamableHttp", null, "https://mcp.linear.app/mcp");
    linear.AddTool("list_issues", "Lista issues");
    linear.ReplaceRequires(["tracker:linear"]);
    return linear;
  }

  private static McpServerAggregate DrawioServer()
  {
    var drawio = McpServerAggregate.Create("drawio", "stdio", "npx", null);
    drawio.AddTool("open", "Abre diagrama");
    return drawio;
  }

  /// <summary>O <c>Requires</c> do servidor era gravado e nunca consultado: todo servidor ativo
  /// ia para todo projeto. Um servidor de Linear nao e anunciado num projeto Jira.</summary>
  [Fact]
  public async Task ListTools_ServerWhoseRequiresTheProjectDoesNotMeet_IsNotAnnounced()
  {
    HaveServers(LinearServer(), DrawioServer());
    CallerOnProject("tracker:jira");

    var tools = await NewService().ListToolsAsync();

    Assert.Equal(["drawio__open"], tools.Select(tool => tool.Name).ToArray());
  }

  [Fact]
  public async Task ListTools_ServerWhoseRequiresTheProjectMeets_IsAnnounced()
  {
    HaveServers(LinearServer());
    CallerOnProject("tracker:linear");

    var tools = await NewService().ListToolsAsync();

    Assert.Equal(["linear__list_issues"], tools.Select(tool => tool.Name).ToArray());
  }

  /// <summary>Sem projeto ativo nao ha perfil a consultar: valem so os servidores universais.
  /// Falha segura - na duvida o servidor com requisito fica de fora.</summary>
  [Fact]
  public async Task ListTools_CallerWithoutActiveProject_OnlyGetsUniversalServers()
  {
    HaveServers(LinearServer(), DrawioServer());

    var tools = await NewService().ListToolsAsync();

    Assert.Equal(["drawio__open"], tools.Select(tool => tool.Name).ToArray());
  }

  /// <summary>Anunciar e executar seguem a mesma regra: uma tool escondida nao pode ser
  /// chamada por quem adivinhar o nome.</summary>
  [Fact]
  public async Task Invoke_ServerWhoseRequiresTheProjectDoesNotMeet_IsRefused()
  {
    HaveServers(LinearServer());
    CallerOnProject("tracker:jira");

    var result = await NewService().InvokeAsync("linear__list_issues", [], Guid.NewGuid());

    Assert.False(result.Success);
    await _mcpClient.DidNotReceiveWithAnyArgs().InvokeToolAsync(default!, default!, default, default);
  }

  /// <summary>O servidor proprio serve a todo projeto, mas as tools de Jira dele nao: num
  /// projeto Linear elas somem do anuncio e as demais continuam.</summary>
  [Fact]
  public async Task ListTools_OwnServer_WithholdsToolsTheProjectDoesNotMeet()
  {
    var own = McpServerAggregate.Create("orchestrator", "stdio", NativeCommand, null);
    own.AddTool("jira_get_issue", "Busca uma issue do Jira");
    own.AddTool("product_db_find", "Consulta a base do produto");
    HaveServers(own);
    var jira = new NativeMcpTool("jira_get_issue", "Busca uma issue do Jira", """{"type":"object"}""", ["tracker:jira"]);
    var database = new NativeMcpTool("product_db_find", "Consulta a base do produto", """{"type":"object"}""");
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.Tools.Returns([jira, database]);
    _nativeTools.ToolsFor(Arg.Any<UserCapabilityProfile>()).Returns([database]);
    CallerOnProject("tracker:linear");

    var tools = await NewService().ListToolsAsync();

    Assert.Equal(["orchestrator__product_db_find"], tools.Select(tool => tool.Name).ToArray());
  }

  [Fact]
  public async Task Invoke_OwnServer_RefusesToolTheProjectDoesNotMeet()
  {
    var own = McpServerAggregate.Create("orchestrator", "stdio", NativeCommand, null);
    own.AddTool("jira_get_issue", "Busca uma issue do Jira");
    HaveServers(own);
    var jira = new NativeMcpTool("jira_get_issue", "Busca uma issue do Jira", """{"type":"object"}""", ["tracker:jira"]);
    _nativeTools.Owns(NativeCommand).Returns(true);
    _nativeTools.Tools.Returns([jira]);
    _nativeTools.ToolsFor(Arg.Any<UserCapabilityProfile>()).Returns(Array.Empty<NativeMcpTool>());
    CallerOnProject("tracker:linear");

    var result = await NewService().InvokeAsync("orchestrator__jira_get_issue", [], Guid.NewGuid());

    Assert.False(result.Success);
    await _nativeTools.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default!, default, default);
  }

  /// <summary>Toda tool executada pelo gateway fica na auditoria com servidor e tool. A
  /// auditoria de requisicao so grava "POST /mcp", e por ela nao da para dizer qual integracao
  /// esta em uso.</summary>
  [Fact]
  public async Task Invoke_RecordsServerAndToolInTheAudit()
  {
    HaveServers(DrawioServer());
    _mcpClient.InvokeToolAsync("open", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(true, "ok", ServerName: "drawio", ToolName: "open"));
    var userId = Guid.NewGuid();

    await NewService().InvokeAsync("drawio__open", [], userId);

    await _audit.Received(1).RecordAsync(
      McpGatewayService.AuditAction,
      userId.ToString(),
      Arg.Any<string>(),
      Arg.Any<string?>(),
      Arg.Any<string?>(),
      Arg.Is<IReadOnlyDictionary<string, string>?>(details =>
        details != null
        && details["tool"] == "drawio__open"
        && details["server"] == "drawio"
        && details["success"] == "true"),
      Arg.Any<CancellationToken>());
  }

  /// <summary>Auditoria fora do ar nao derruba a chamada, que ja aconteceu.</summary>
  [Fact]
  public async Task Invoke_AuditFailure_DoesNotBreakTheCall()
  {
    HaveServers(DrawioServer());
    _mcpClient.InvokeToolAsync("open", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(true, "ok", ServerName: "drawio", ToolName: "open"));
    _audit.RecordAsync(default!, default!, default!, default, default, default, default)
      .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("auditoria indisponivel")));

    var result = await NewService().InvokeAsync("drawio__open", [], Guid.NewGuid());

    Assert.True(result.Success);
  }
}
