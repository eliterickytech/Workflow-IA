using PeopleBudget.Orchestrator.Domain.ValueObjects;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Mcp;

public class HybridAgentToolProviderTests
{
  [Fact]
  public async Task QualifiedConnectorUsesTypedNativeFunctionWithoutExternalDiscovery()
  {
    var command = NativeMcpConnector.Command("linear");
    var server = McpServerAggregate.Create("linear", "StreamableHttp", command, "/mcp");
    _serverRepository.GetByNameAsync("linear", Arg.Any<CancellationToken>()).Returns(server);
    _nativeHost.Owns(command).Returns(true);
    _nativeHost.ToolsFor(Arg.Any<UserCapabilityProfile>()).Returns([
      new NativeMcpTool("get_issue", "Linear", "{\"type\":\"object\",\"properties\":{\"id\":{\"type\":\"string\"}}}", ConnectorKey: "linear"),
      new NativeMcpTool("get_metadata", "Figma", "{\"type\":\"object\"}", ConnectorKey: "figma")]);
    _nativeHost.InvokeAsync("get_issue", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext?>()).Returns(new MCPToolResult(true, "{}"));
    SetupCatalog(BuildTool("linear", "get_issue", "linear_get_issue"));
    var provided = await CreateProvider().CreateAsync(BuildRequest());
    var function = Assert.IsAssignableFrom<AIFunction>(Assert.Single(provided.Tools));
    Assert.Contains("id", function.JsonSchema.GetRawText());
    await function.InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?> { ["id"] = "ISSUE-1" }));
    await _nativeHost.Received(1).InvokeAsync("get_issue", Arg.Is<Dictionary<string, object>>(a => a["id"].ToString() == "ISSUE-1"), Arg.Any<CancellationToken>(), Arg.Is<NativeMcpServerContext?>(s => s != null && s.ConnectorKey == "linear"));
    await _transportClient.DidNotReceiveWithAnyArgs().ListToolsAsync(default!, default, default);
  }

  [Fact]
  public async Task DatabaseToolsKeepDistinctEnvironmentAndProjectContexts()
  {
    var projectId = Guid.NewGuid();
    var request = BuildRequest() with { ProjectId = projectId };
    foreach (var environment in new[] { "dev", "prod" })
    {
      var name = $"mongodb-{environment}";
      var server = McpServerAggregate.Create(name, "stdio", OwnServerCommand,
        environment: new() { ["PRODUCT_DB_ENVIRONMENT"] = environment });
      _serverRepository.GetByNameAsync(name, Arg.Any<CancellationToken>()).Returns(server);
    }
    _nativeHost.Owns(OwnServerCommand).Returns(true);
    _nativeHost.ToolsFor(Arg.Any<UserCapabilityProfile>()).Returns(new[] { NativeTool("product_db_indexes") });
    _nativeHost.InvokeAsync("product_db_indexes", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<NativeMcpServerContext>())
      .Returns(new MCPToolResult(true, "{}"));
    SetupCatalog(BuildTool("mongodb-dev", "product_db_indexes", "mongodb_dev_indexes"),
      BuildTool("mongodb-prod", "product_db_indexes", "mongodb_prod_indexes"));
    var provided = await CreateProvider().CreateAsync(request);
    Assert.Equal(2, provided.Tools.Count);
    await InvokeTool(Assert.Single(provided.Tools, t => t.Name == "mongodb_prod_indexes"), "{\"tenant\":\"test\",\"collection\":\"Employee\"}");
    await _nativeHost.Received(1).InvokeAsync("product_db_indexes", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(),
      Arg.Is<NativeMcpServerContext>(s => s.ProjectId == projectId && s.Name == "mongodb-prod" && s.Environment["PRODUCT_DB_ENVIRONMENT"] == "prod"));
    Assert.Equal("mongodb-prod", Assert.Single(provided.Invocations).ServerName);
  }

  private const string OwnServerCommand = "{ORCHESTRATOR_NATIVE}";

  private readonly IAgentMcpToolCatalog _catalog = Substitute.For<IAgentMcpToolCatalog>();
  private readonly IMCPClient _mcpClient = Substitute.For<IMCPClient>();
  private readonly INativeMcpToolHost _nativeHost = Substitute.For<INativeMcpToolHost>();
  private readonly IMcpTransportClient _transportClient = Substitute.For<IMcpTransportClient>();
  private readonly IMcpServerRepository _serverRepository = Substitute.For<IMcpServerRepository>();
  private readonly IMcpCredentialResolver _credentials = Substitute.For<IMcpCredentialResolver>();

  private HybridAgentToolProvider CreateProvider()
    => new(
      _catalog, _mcpClient, _nativeHost,
      _transportClient, _serverRepository, _credentials,
      NullLogger<HybridAgentToolProvider>.Instance);

  /// <summary>Registra um servidor PROPRIO: o marcador vive no comando, e e o host
  /// quem responde se o comando e dele — mesma regra do gateway MCP.</summary>
  private void SetupOwnServer(string serverName, params NativeMcpTool[] tools)
  {
    var server = McpServerAggregate.Create(serverName, "stdio", OwnServerCommand);
    _serverRepository.GetByNameAsync(serverName, Arg.Any<CancellationToken>()).Returns(server);
    _nativeHost.Owns(OwnServerCommand).Returns(true);
    _nativeHost.Tools.Returns(tools);
    _nativeHost.ToolsFor(Arg.Any<UserCapabilityProfile>()).Returns(tools);
  }

  private static NativeMcpTool NativeTool(string name)
    => new(name, $"desc {name}", """{"type":"object","properties":{"collection":{"type":"string"},"sprint":{"type":"string"},"activity":{"type":"string"}}}""");

  private void SetupNativeSchema(string serverName, string toolName, string inputSchemaJson)
  {
    var server = McpServerAggregate.Create(serverName, "stdio", "cmd");
    _serverRepository.GetByNameAsync(serverName, Arg.Any<CancellationToken>()).Returns(server);
    _transportClient.ListToolsAsync(Arg.Any<McpServerAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new List<McpDiscoveredTool> { new(toolName, "desc", inputSchemaJson) });
  }

  private void SetupCatalog(params ResolvedAgentMcpTool[] tools)
  {
    var resolved = new ResolvedAgentMcpToolCatalog(
      tools,
      tools.Select(t => t.RequestedToolName).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
      tools.Select(t => t.ServerName).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

    _catalog.ResolveAsync(Arg.Any<Agent>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(resolved);
  }

  private static ResolvedAgentMcpTool BuildTool(
    string server,
    string toolName,
    string functionName)
  {
    var skill = Skill.Create("jira-read", "desc", ESkillCategory.Knowledge, Guid.NewGuid());
    skill.ConfigureMCP(server, toolName);
    return new ResolvedAgentMcpTool(skill, functionName, toolName, server, "desc");
  }

  private static AgentExecutionRequest BuildRequest()
  {
    var agent = Agent.Create("Test Agent", "desc", Guid.NewGuid());
    var workflow = Workflow.Create(
      "WF", "desc", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid(),
      useRAG: false, enableCheckpoints: false);
    workflow.AddStep(agent.Id, agent.Name, 1);

    return new AgentExecutionRequest(
      agent,
      "ACT",
      "context",
      new List<string> { "management" },
      workflow,
      workflow.Steps.Single(),
      ComposedPromptContext.FromFlat("sys", "user", 42),
      new ResolvedLlmConfig("key", "gpt-4o-mini", null, "test"),
      Workspace: null);
  }

  private static ValueTask<object?> InvokeTool(AITool tool, string argumentsJson)
  {
    var function = (AIFunction)tool;
    var args = new AIFunctionArguments(new Dictionary<string, object> { ["argumentsJson"] = argumentsJson });
    return function.InvokeAsync(args, CancellationToken.None);
  }

  [Fact]
  public async Task CreateAsync_EmptyCatalog_ReturnsNoTools()
  {
    SetupCatalog();
    var provided = await CreateProvider().CreateAsync(BuildRequest());

    Assert.Empty(provided.Tools);
    Assert.Empty(provided.Invocations);
  }

  [Fact]
  public async Task CreateAsync_OnlyMcpTool_CreatesSingleFunction()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    var tool = Assert.Single(provided.Tools);
    Assert.Equal("jira_get_issue", tool.Name);
  }

  /// <summary>Agente com tools atribuidas direto recebe so as tools proprias atribuidas: o banco do
  /// produto nao vaza para quem nao o tem.</summary>
  [Fact]
  public async Task CreateAsync_OwnServer_ComAtribuicaoDireta_EntregaSoAsAtribuidas()
  {
    SetupOwnServer(
      "orchestrator",
      NativeTool("jira_get_issue"),
      NativeTool("product_db_find"),
      NativeTool("workflow_api_start_tracking"));
    SetupCatalog(
      new ResolvedAgentMcpTool(null, "orchestrator_jira_get_issue", "jira_get_issue", "orchestrator", "desc"),
      new ResolvedAgentMcpTool(null, "orchestrator_workflow_api_start_tracking", "workflow_api_start_tracking", "orchestrator", "desc"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    Assert.Equal(new[] { "jira_get_issue", "workflow_api_start_tracking" }, provided.Tools.Select(t => t.Name).OrderBy(n => n));
  }

  [Fact]
  public async Task CreateAsync_OwnServer_ExposesFullNativeSurface()
  {
    SetupOwnServer(
      "orchestrator",
      NativeTool("jira_get_issue"),
      NativeTool("orchestrator_db_read_find"),
      NativeTool("workflow_api_start_tracking"));
    SetupCatalog(BuildTool("orchestrator", "ignored", "ignored_fn"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    Assert.Equal(3, provided.Tools.Count);
    Assert.Contains(provided.Tools, t => t.Name == "jira_get_issue");
    Assert.Contains(provided.Tools, t => t.Name == "orchestrator_db_read_find");
    Assert.Contains(provided.Tools, t => t.Name == "workflow_api_start_tracking");
    Assert.DoesNotContain(provided.Tools, t => t.Name == "ignored_fn");
  }

  [Fact]
  public async Task CreateAsync_OwnServerDetectedByCommand_NotByName()
  {
    SetupOwnServer("qualquer-nome-que-o-admin-escolheu", NativeTool("orchestrator_db_read_count"));
    SetupCatalog(BuildTool("qualquer-nome-que-o-admin-escolheu", "ignored", "ignored_fn"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    var tool = Assert.Single(provided.Tools);
    Assert.Equal("orchestrator_db_read_count", tool.Name);
  }

  [Fact]
  public async Task CreateAsync_ServerNamedLikeLegacyInternal_ButNotOwned_GoesThroughMcpPath()
  {
    var server = McpServerAggregate.Create("orchestrator-database", "stdio", "npx algum-server");
    _serverRepository.GetByNameAsync("orchestrator-database", Arg.Any<CancellationToken>()).Returns(server);
    SetupCatalog(BuildTool("orchestrator-database", "some_tool", "some_fn"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    var tool = Assert.Single(provided.Tools);
    Assert.Equal("some_fn", tool.Name);
  }

  [Fact]
  public async Task CreateAsync_MixedServers_CombinesOwnAndMcpTools()
  {
    SetupOwnServer("orchestrator", NativeTool("orchestrator_db_read_find"), NativeTool("jira_get_issue"));
    SetupCatalog(
      BuildTool("orchestrator", "a", "fn_a"),
      BuildTool("terceiro", "get_issue", "terceiro_get_issue"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    Assert.Equal(3, provided.Tools.Count);
    Assert.Contains(provided.Tools, t => t.Name == "terceiro_get_issue");
  }

  [Fact]
  public async Task InvokeOwnTool_DelegatesToHost_AndRecordsWithAgentSource()
  {
    SetupOwnServer("orchestrator", NativeTool("orchestrator_db_read_count"));
    SetupCatalog(BuildTool("orchestrator", "ignored", "ignored_fn"));
    _nativeHost
      .InvokeAsync("orchestrator_db_read_count", Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>())
      .Returns(new MCPToolResult(
        true,
        "42",
        ToolName: "orchestrator_db_read_count",
        InvocationSource: "mcp-gateway-in-process"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    var function = (AIFunction)Assert.Single(provided.Tools);
    var args = new AIFunctionArguments(new Dictionary<string, object> { ["collection"] = "mcp_servers" });
    await function.InvokeAsync(args, CancellationToken.None);

    var recorded = Assert.Single(provided.Invocations);
    Assert.True(recorded.Success);
    Assert.Equal("42", recorded.Output);
    Assert.Equal("agent-native-csharp-tool", recorded.InvocationSource);
    Assert.Equal("native", recorded.ServerName);
  }

  [Fact]
  public async Task InvokeOwnTool_StartTracking_FillsDefaultsFromExecutionContext()
  {
    SetupOwnServer("orchestrator", NativeTool("workflow_api_start_tracking"));
    SetupCatalog(BuildTool("orchestrator", "ignored", "ignored_fn"));
    Dictionary<string, object>? captured = null;
    _nativeHost
      .InvokeAsync(
        "workflow_api_start_tracking",
        Arg.Do<Dictionary<string, object>>(p => captured = p),
        Arg.Any<CancellationToken>())
      .Returns(new MCPToolResult(true, "{}"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    var function = (AIFunction)Assert.Single(provided.Tools);
    var args = new AIFunctionArguments(new Dictionary<string, object>
    {
      ["sprint"] = "S1",
      ["activity"] = "RIC-228"
    });
    await function.InvokeAsync(args, CancellationToken.None);

    Assert.NotNull(captured);
    Assert.Equal("S1", captured!["sprint"]);
    Assert.Equal("context", captured["context"]);
    Assert.Equal("management", captured["projects"]);
  }

  [Fact]
  public async Task InvokeOwnTool_StartTracking_DoesNotOverrideExplicitArguments()
  {
    SetupOwnServer("orchestrator", NativeTool("workflow_api_start_tracking"));
    SetupCatalog(BuildTool("orchestrator", "ignored", "ignored_fn"));
    Dictionary<string, object>? captured = null;
    _nativeHost
      .InvokeAsync(
        "workflow_api_start_tracking",
        Arg.Do<Dictionary<string, object>>(p => captured = p),
        Arg.Any<CancellationToken>())
      .Returns(new MCPToolResult(true, "{}"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    var function = (AIFunction)Assert.Single(provided.Tools);
    var args = new AIFunctionArguments(new Dictionary<string, object>
    {
      ["sprint"] = "S1",
      ["activity"] = "RIC-228",
      ["context"] = "contexto explicito"
    });
    await function.InvokeAsync(args, CancellationToken.None);

    Assert.Equal("contexto explicito", captured!["context"]);
  }

  [Fact]
  public async Task InvokeMcpTool_Success_RecordsResult_AndConvertsAllValueKinds()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    var okResult = new MCPToolResult(true, "OK", ServerName: "jira", ToolName: "get_issue");
    Dictionary<string, object>? captured = null;
    _mcpClient
      .InvokeToolAsync(
        Arg.Any<string>(),
        Arg.Do<Dictionary<string, object>>(p => captured = p),
        Arg.Any<CancellationToken>(),
        Arg.Any<MCPInvocationContext>())
      .Returns(okResult);

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    var json = """
      { "s": "txt", "i": 42, "d": 3.5, "t": true, "f": false, "n": null, "arr": [1, "two"], "obj": { "k": "v" } }
      """;
    await InvokeTool(provided.Tools.Single(), json);

    Assert.NotNull(captured);
    Assert.Equal("txt", captured!["s"]);
    Assert.Equal(42d, captured["i"]);
    Assert.Equal(3.5d, captured["d"]);
    Assert.Equal(true, captured["t"]);
    Assert.Equal(false, captured["f"]);
    Assert.Equal(string.Empty, captured["n"]); // JsonValueKind.Null => string.Empty
    Assert.IsType<List<object>>(captured["arr"]);
    Assert.IsType<Dictionary<string, object>>(captured["obj"]);
    Assert.Same(okResult, Assert.Single(provided.Invocations));
  }

  [Fact]
  public async Task InvokeMcpTool_NullAndEmptyArguments_UseEmptyParameters()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    Dictionary<string, object>? captured = null;
    _mcpClient
      .InvokeToolAsync(
        Arg.Any<string>(),
        Arg.Do<Dictionary<string, object>>(p => captured = p),
        Arg.Any<CancellationToken>(),
        Arg.Any<MCPInvocationContext>())
      .Returns(new MCPToolResult(true, "OK"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    await InvokeTool(provided.Tools.Single(), "   ");

    Assert.NotNull(captured);
    Assert.Empty(captured!);
  }

  [Fact]
  public async Task InvokeMcpTool_FailureWithError_RecordsFailedResult()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    _mcpClient
      .InvokeToolAsync(
        Arg.Any<string>(),
        Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(),
        Arg.Any<MCPInvocationContext>())
      .Returns(new MCPToolResult(false, "", Error: "boom", ServerName: "jira", ToolName: "get_issue"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    await InvokeTool(provided.Tools.Single(), "{}");

    var recorded = Assert.Single(provided.Invocations);
    Assert.False(recorded.Success);
    Assert.Equal("boom", recorded.Error);
  }

  [Fact]
  public async Task InvokeMcpTool_FailureWithoutError_StillRecordsResult()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    _mcpClient
      .InvokeToolAsync(
        Arg.Any<string>(),
        Arg.Any<Dictionary<string, object>>(),
        Arg.Any<CancellationToken>(),
        Arg.Any<MCPInvocationContext>())
      .Returns(new MCPToolResult(false, "", Error: null, ServerName: "jira", ToolName: "get_issue"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    await InvokeTool(provided.Tools.Single(), "{}");

    var recorded = Assert.Single(provided.Invocations);
    Assert.False(recorded.Success);
    Assert.Null(recorded.Error);
  }

  [Fact]
  public async Task InvokeMcpTool_InvalidJson_RecordsInvalidArguments_WithoutCallingClient()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    await InvokeTool(provided.Tools.Single(), "{ not json");

    var recorded = Assert.Single(provided.Invocations);
    Assert.False(recorded.Success);
    Assert.Contains("Invalid MCP tool arguments for 'get_issue'", recorded.Error);
    Assert.Equal("agent-native-tool", recorded.InvocationSource);
    await _mcpClient.DidNotReceive().InvokeToolAsync(
      Arg.Any<string>(),
      Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(),
      Arg.Any<MCPInvocationContext>());
  }

  [Fact]
  public async Task InvokeMcpTool_NonObjectRoot_RecordsInvalidArguments()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    await InvokeTool(provided.Tools.Single(), "[1, 2, 3]");

    var recorded = Assert.Single(provided.Invocations);
    Assert.False(recorded.Success);
    Assert.Contains("Tool arguments must be a JSON object", recorded.Error);
  }

  [Fact]
  public async Task CreateAsync_McpToolWithNativeSchema_ExposesServerJsonSchema()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    SetupNativeSchema(
      "jira", "get_issue",
      """{ "type": "object", "properties": { "issueKey": { "type": "string" } }, "required": ["issueKey"] }""");

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    var tool = (AIFunction)Assert.Single(provided.Tools);
    Assert.Equal("jira_get_issue", tool.Name);
    var schema = tool.JsonSchema.GetRawText();
    Assert.Contains("issueKey", schema);
    Assert.DoesNotContain("argumentsJson", schema);
  }

  [Fact]
  public async Task CreateAsync_McpToolWithoutNativeSchema_FallsBackToGenericWrapper()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    var server = McpServerAggregate.Create("jira", "stdio", "cmd");
    _serverRepository.GetByNameAsync("jira", Arg.Any<CancellationToken>()).Returns(server);
    _transportClient.ListToolsAsync(Arg.Any<McpServerAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new List<McpDiscoveredTool> { new("get_issue", "desc", InputSchemaJson: null) });

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    var tool = (AIFunction)Assert.Single(provided.Tools);
    Assert.Equal("jira_get_issue", tool.Name);
    Assert.Contains("argumentsJson", tool.JsonSchema.GetRawText());
  }

  [Fact]
  public async Task CreateAsync_SchemaDiscoveryThrows_FallsBackToGenericWrapper()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    var server = McpServerAggregate.Create("jira", "stdio", "cmd");
    _serverRepository.GetByNameAsync("jira", Arg.Any<CancellationToken>()).Returns(server);
    _transportClient.ListToolsAsync(Arg.Any<McpServerAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns<IReadOnlyList<McpDiscoveredTool>>(_ => throw new InvalidOperationException("server down"));

    var provided = await CreateProvider().CreateAsync(BuildRequest());

    var tool = (AIFunction)Assert.Single(provided.Tools);
    Assert.Contains("argumentsJson", tool.JsonSchema.GetRawText());
  }

  [Fact]
  public async Task InvokeNativeMcpTool_RoutesThroughClient_AndRecords()
  {
    SetupCatalog(BuildTool("jira", "get_issue", "jira_get_issue"));
    SetupNativeSchema(
      "jira", "get_issue",
      """{ "type": "object", "properties": { "issueKey": { "type": "string" } } }""");
    var okResult = new MCPToolResult(true, "OK", ServerName: "jira", ToolName: "get_issue");
    Dictionary<string, object>? captured = null;
    _mcpClient
      .InvokeToolAsync(
        Arg.Any<string>(),
        Arg.Do<Dictionary<string, object>>(p => captured = p),
        Arg.Any<CancellationToken>(),
        Arg.Any<MCPInvocationContext>())
      .Returns(okResult);

    var provided = await CreateProvider().CreateAsync(BuildRequest());
    var tool = (AIFunction)Assert.Single(provided.Tools);
    var args = new AIFunctionArguments(new Dictionary<string, object> { ["issueKey"] = "RIC-88" });
    await tool.InvokeAsync(args, CancellationToken.None);

    Assert.NotNull(captured);
    Assert.Equal("RIC-88", captured!["issueKey"]);
    Assert.Same(okResult, Assert.Single(provided.Invocations));
  }

  // ==== Subagente como tool ====

  private readonly IAgentRepository _agents = Substitute.For<IAgentRepository>();
  private readonly ISubAgentInvoker _invoker = Substitute.For<ISubAgentInvoker>();

  private HybridAgentToolProvider CreateProviderWithSubAgents()
    => new(
      _catalog, _mcpClient, _nativeHost,
      _transportClient, _serverRepository, _credentials,
      NullLogger<HybridAgentToolProvider>.Instance, _agents, _invoker);

  private Agent RegisterDevops()
  {
    var devops = Agent.Create("DevopsEngineer", "Cria branch e abre PR", Guid.NewGuid(), displayName: "Devops");
    _agents.GetByIdAsync(devops.Id, Arg.Any<CancellationToken>()).Returns(devops);
    return devops;
  }

  [Fact]
  public async Task AgenteComSubagente_RecebeToolQueDelega()
  {
    SetupCatalog();
    var devops = RegisterDevops();
    var request = BuildRequest();
    request.Agent.AddSubAgent(devops.Id);
    _invoker.InvokeAsync(request, devops, "criar branch DRH-1", Arg.Any<CancellationToken>()).Returns("branch criada");

    var provided = await CreateProviderWithSubAgents().CreateAsync(request);

    var tool = (AIFunction)Assert.Single(provided.Tools);
    Assert.Equal("subagente_devops", tool.Name);
    var result = await tool.InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?> { ["tarefa"] = "criar branch DRH-1" }));
    Assert.Equal("branch criada", result?.ToString());
  }

  [Fact]
  public async Task Subagente_NaoRecebeSubagentes()
  {
    SetupCatalog();
    var devops = RegisterDevops();
    var request = BuildRequest() with { SubAgentDepth = 1 };
    request.Agent.AddSubAgent(devops.Id);

    var provided = await CreateProviderWithSubAgents().CreateAsync(request);

    Assert.Empty(provided.Tools);
  }
}
