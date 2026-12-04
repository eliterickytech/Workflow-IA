using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;
using PeopleBudget.Orchestrator.Migrations.Scripts;
using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

public sealed class NativeConnectorsTests
{
  [Fact]
  public async Task AzureCreatesPullRequestWithoutStartingMcpProcessAndPreservesTemplate()
  {
    var f = new ConnectorFixture("azure-devops"); var tool = new AzureDevOpsNativeTools(f.Services);
    const string description = "## Entrega\n\n- [x] Acentuação preservada\n- [ ] Validacao humana\n\n`$value`";
    f.Handler.Body = "{\"pullRequestId\":123,\"isDraft\":true}";
    var result = await tool.InvokeAsync("repo_pull_request_write", new Dictionary<string, object> {
      ["action"] = "create", ["repositoryId"] = "repo-id", ["sourceRefName"] = "DRHOPERACAO-834", ["targetRefName"] = "dev",
      ["title"] = "DRHOPERACAO-834: Corrige centro de custo", ["description"] = description, ["isDraft"] = true });
    Assert.Contains("123", result);
    var request = Assert.Single(f.Handler.Requests);
    Assert.Equal(HttpMethod.Post, request.Method);
    Assert.Equal("https://dev.azure.com/totvstfs/HR-PeopleBudget/_apis/git/repositories/repo-id/pullrequests?api-version=7.1", request.Url);
    var body = JsonNode.Parse(request.Body)!;
    Assert.Equal(description, body["description"]!.GetValue<string>());
    Assert.Equal("refs/heads/DRHOPERACAO-834", body["sourceRefName"]!.GetValue<string>());
    Assert.True(body["isDraft"]!.GetValue<bool>());
    Assert.Equal("Basic", request.Auth?.Scheme);
    Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + ConnectorFixture.Token)), request.Auth?.Parameter);
    Assert.Null(f.Http.DefaultRequestHeaders.Authorization);
  }

  [Fact]
  public async Task AzureRepositoryUsesNameWithoutExternalDiscovery()
  {
    var f = new ConnectorFixture("azure-devops");
    await new AzureDevOpsNativeTools(f.Services).InvokeAsync("repo_repository", new Dictionary<string, object> { ["action"] = "get", ["repositoryNameOrId"] = "worker product" });
    Assert.Contains("repositories/worker%20product?", Assert.Single(f.Handler.Requests).Url);
  }

  [Fact]
  public async Task FailedWriteIsNotRetriedAndDoesNotExposeToken()
  {
    var f = new ConnectorFixture("azure-devops"); f.Handler.Status = HttpStatusCode.Forbidden;
    var error = await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() => new AzureDevOpsNativeTools(f.Services).InvokeAsync("repo_pull_request_write", new Dictionary<string, object> {
      ["action"] = "create", ["repositoryId"] = "repo", ["sourceRefName"] = "issue", ["targetRefName"] = "dev", ["title"] = "Title", ["description"] = "Template" }));
    Assert.Contains("403", error.Message); Assert.DoesNotContain(ConnectorFixture.Token, error.Message); Assert.Single(f.Handler.Requests);
  }

  [Fact]
  public async Task AzureRejectsDifferentProjectAndUntrustedOrganizationBeforeSendingToken()
  {
    var f = new ConnectorFixture("azure-devops"); var tool = new AzureDevOpsNativeTools(f.Services);
    await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() => tool.InvokeAsync("repo_repository", new Dictionary<string, object> { ["action"] = "list", ["project"] = "OtherProject" }));
    f.Configuration.DevOps!.Organization = "https://attacker.invalid/totvstfs";
    await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() => tool.InvokeAsync("repo_repository", new Dictionary<string, object> { ["action"] = "list" }));
    Assert.Empty(f.Handler.Requests);
  }

  [Fact]
  public async Task MissingCredentialDoesNotCallService()
  {
    var f = new ConnectorFixture("azure-devops");
    f.Credentials.ResolveAsync(f.UserId, f.Server, f.ProjectId, Arg.Any<CancellationToken>()).Returns(new McpCredentialResolution(null, "Credencial pessoal ausente."));
    await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() => new AzureDevOpsNativeTools(f.Services).InvokeAsync("core_list_projects", new Dictionary<string, object>()));
    Assert.Empty(f.Handler.Requests);
  }

  [Fact]
  public async Task NativeHostDoesNotExposeToolThroughAnotherConnector()
  {
    var f = new ConnectorFixture("azure-devops");
    var host = new NativeOrchestratorMcpToolHost([new AzureDevOpsNativeTools(f.Services)], f.Context);
    var wrong = await host.InvokeAsync("repo_repository", new Dictionary<string, object> { ["action"] = "list" }, server: new NativeMcpServerContext("figma", null, new Dictionary<string, string>(), "figma"));
    Assert.False(wrong.Success); Assert.Empty(f.Handler.Requests);
    var right = await host.InvokeAsync("repo_repository", new Dictionary<string, object> { ["action"] = "list" }, server: f.ServerContext);
    Assert.True(right.Success); Assert.Single(f.Handler.Requests);
  }

  [Theory]
  [InlineData("npx -y @azure-devops/mcp", "stdio", null)]
  [InlineData(null, "StreamableHttp", "https://external.invalid/mcp")]
  public async Task TransportNeverExecutesExternalMcp(string? command, string transport, string? url)
  {
    var host = new NativeOrchestratorMcpToolHost([]);
    using var provider = new ServiceCollection().AddSingleton<INativeMcpToolHost>(host).BuildServiceProvider();
    var adapter = new InProcessMcpTransportClient(provider);
    var server = McpServer.Create("external", transport, command, url);
    var result = await adapter.InvokeToolAsync(server, "anything", new());
    Assert.False(result.Success); Assert.Contains("externos", result.Error);
    await Assert.ThrowsAsync<InvalidOperationException>(() => adapter.ListToolsAsync(server));
  }

  [Fact]
  public void CompiledCatalogHasSchemasAndUniqueToolsPerConnector()
  {
    Assert.Equal(11, NativeConnectorCatalog.All.Count);
    foreach (var (key, tools) in NativeConnectorCatalog.All)
    {
      Assert.NotEmpty(tools); Assert.Equal(tools.Count, tools.Select(t => t.Name).Distinct().Count());
      foreach (var tool in tools)
      {
        Assert.Equal(key, tool.ConnectorKey);
        using var json = JsonDocument.Parse(tool.InputSchemaJson); Assert.Equal("object", json.RootElement.GetProperty("type").GetString());
        Assert.True(NativeMcpConnector.BelongsTo(tool, NativeMcpConnector.Command(key)));
        Assert.False(NativeMcpConnector.BelongsTo(tool, INativeMcpToolHost.NativeMarker));
      }
    }
  }

  [Fact]
  public async Task DatadogRumPreservesPaginationAndDoesNotTruncateEvents()
  {
    var f = new ConnectorFixture("datadog"); f.Handler.Body = "{\"data\":[{\"id\":\"event-1\"}],\"meta\":{\"page\":{\"after\":\"next-cursor\"}}}";
    var result = await new DatadogNativeTools(f.Services).InvokeAsync("search_datadog_rum_events", new Dictionary<string, object> {
      ["query"] = "@context.tenant:totvs", ["from"] = "2026-11-01T00:00:00Z", ["to"] = "2026-11-02T00:00:00Z", ["cursor"] = "previous", ["limit"] = 100 });
    Assert.Equal(f.Handler.Body, result);
    var request = Assert.Single(f.Handler.Requests); var body = JsonNode.Parse(request.Body)!;
    Assert.EndsWith("/api/v2/rum/events/search", request.Url);
    Assert.Equal("previous", body["page"]!["cursor"]!.GetValue<string>());
    Assert.Equal("@context.tenant:totvs", body["filter"]!["query"]!.GetValue<string>());
  }

  [Fact]
  public async Task DatadogKeepsPortalCountAliasWithNativeRumAggregation()
  {
    var f = new ConnectorFixture("datadog"); f.Handler.Body = "{\"data\":{\"buckets\":[{\"computes\":{\"c0\":123}}]}}";
    var result = await new DatadogNativeTools(f.Services).InvokeAsync("aggregate_rum_events", new Dictionary<string, object> {
      ["query"] = "@type:view", ["computes"] = new[] { new { field = "*", aggregation = "COUNT", output = "export_total" } } });
    var body = JsonNode.Parse(Assert.Single(f.Handler.Requests).Body)!;
    Assert.Equal("count", body["compute"]![0]!["aggregation"]!.GetValue<string>());
    Assert.Equal(123, JsonNode.Parse(result)!["data"]!["buckets"]![0]!["computes"]!["export_total"]!.GetValue<int>());
  }

  [Fact]
  public async Task BackgroundPortalCallCarriesUserAndProjectWithoutHttpOrCliSession()
  {
    var f = new ConnectorFixture("datadog");
    f.CurrentUser.UserId.Returns((Guid?)null); f.CurrentUser.ActiveProjectId.Returns((Guid?)null); f.Context.Server = null;
    f.Server.AddTool("search_datadog_rum_events", "RUM");
    f.Servers.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<McpServer> { f.Server });
    using var provider = new ServiceCollection().AddSingleton<INativeMcpToolHost>(new NativeOrchestratorMcpToolHost([new DatadogNativeTools(f.Services)], f.Context)).BuildServiceProvider();
    var factory = new MCPClientFactory(f.Servers, new InProcessMcpTransportClient(provider),
      Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Security.ISecretProtector>(),
      Substitute.For<Microsoft.Extensions.Logging.ILogger<MCPClientFactory>>(), provider);
    var skills = Substitute.For<ISkillRepository>();
    skills.FindAsync(Arg.Any<PeopleBudget.Orchestrator.Domain.Specifications.ISpecification<PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill>>(), Arg.Any<CancellationToken>()).Returns(new List<PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill>());
    var client = new MCPClient(skills, f.Servers, Substitute.For<IUserRepository>(), factory, f.Credentials, Substitute.For<Microsoft.Extensions.Logging.ILogger<MCPClient>>());
    var result = await client.InvokeToolAsync("search_datadog_rum_events", [], context: new MCPInvocationContext(
      UserId: new PeopleBudget.Orchestrator.Domain.ValueObjects.UserId(f.UserId), ProjectId: f.ProjectId,
      AllowedTools: ["search_datadog_rum_events"], AllowedServers: ["datadog"]));
    Assert.True(result.Success, result.Error); Assert.Single(f.Handler.Requests); Assert.Null(f.Context.Server);
    await f.Credentials.Received().ResolveAsync(f.UserId, f.Server, f.ProjectId, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task LinearUsesGraphqlVariablesInsteadOfInterpolatingUserText()
  {
    var f = new ConnectorFixture("linear"); var title = "Title\" } mutation { bad }";
    await new ServiceApiNativeTools("linear", f.Services).InvokeAsync("create_issue", new Dictionary<string, object> { ["teamId"] = "team", ["title"] = title });
    var body = JsonNode.Parse(Assert.Single(f.Handler.Requests).Body)!;
    Assert.Equal(title, body["variables"]!["input"]!["title"]!.GetValue<string>());
    Assert.DoesNotContain(title, body["query"]!.GetValue<string>());
  }

  [Fact]
  public void MigrationPreservesIdsDisabledToolsAndPersonalCredentialReferences()
  {
    var serverId = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    var toolId = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    var original = new BsonDocument { { "_id", serverId }, { "name", "azure-devops" }, { "transport", "stdio" },
      { "command", "npx -y @azure-devops/mcp totvstfs" }, { "isActive", false }, { "projectId", serverId },
      { "tools", new BsonArray { new BsonDocument { { "_id", toolId }, { "mcpServerId", serverId }, { "name", "repo_repository" }, { "description", "old" }, { "isEnabled", false } } } } };
    var updated = M104_NativeMafHttpConnectors.Convert(original);
    Assert.Equal(serverId, updated["_id"]); Assert.Equal(serverId, updated["projectId"]);
    Assert.False(updated["isActive"].AsBoolean); Assert.Equal("StreamableHttp", updated["transport"].AsString);
    var tool = updated["tools"].AsBsonArray.OfType<BsonDocument>().Single(t => t["name"] == "repo_repository");
    Assert.Equal(toolId, tool["_id"]); Assert.False(tool["isEnabled"].AsBoolean);
    Assert.Equal(updated, M104_NativeMafHttpConnectors.Convert(updated));
    Assert.Equal("stdio", original["transport"].AsString);
  }

  [Fact]
  public void MarkdownStripsExecutableHtmlAndExtractsReadableText()
  {
    var result = MarkdownNativeTools.Html("<h1>Entrega</h1><script>secret()</script><p>Texto <strong>validado</strong></p>");
    Assert.Contains("# Entrega", result); Assert.Contains("**validado**", result); Assert.DoesNotContain("secret", result);
  }

  [Fact]
  public void DiagramRejectsUnsupportedMermaidAndPreservesEdges()
  {
    Assert.Throws<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() => DiagramNativeTools.Mermaid("sequenceDiagram\nA->>B: hello"));
    var xml = DiagramNativeTools.Mermaid("flowchart LR\nA[Inicio] --> B[Fim]").ToString();
    Assert.Contains("Inicio", xml); Assert.Contains("source=\"A\"", xml); Assert.Contains("target=\"B\"", xml);
  }

  [Fact]
  public async Task PostmanSearchUsesAccessibleElementsInsteadOfAnUnpublishedSearchEndpoint()
  {
    var f = new ConnectorFixture("postman"); f.Handler.Body = "{\"collections\":[{\"name\":\"TOTVS API\",\"id\":\"one\"}]}";
    var result = await new ServiceApiNativeTools("postman", f.Services).InvokeAsync("searchPostmanElements", new Dictionary<string, object> { ["query"] = "TOTVS" });
    Assert.Contains("TOTVS API", result); Assert.Equal(3, f.Handler.Requests.Count);
    Assert.All(f.Handler.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
    Assert.DoesNotContain(f.Handler.Requests, r => r.Url.Contains("search-all"));
  }

  [Fact]
  public void XlsxConversionPreservesBlankColumns()
  {
    using var stream = new MemoryStream();
    using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
    {
      using var writer = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open());
      writer.Write("<worksheet><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>A</t></is></c><c r=\"C1\" t=\"inlineStr\"><is><t>C</t></is></c></row></sheetData></worksheet>");
    }
    Assert.Contains("| A |  | C |", MarkdownNativeTools.ConvertDocument(stream.ToArray(), ".xlsx"));
  }

  [Theory]
  [InlineData("127.0.0.1")]
  [InlineData("::1")]
  [InlineData("::ffff:192.168.1.1")]
  [InlineData("169.254.169.254")]
  [InlineData("100.64.0.1")]
  public void DocumentDownloadRejectsPrivateAddresses(string address)
    => Assert.True(PublicDocumentDownload.IsPrivate(IPAddress.Parse(address)));

  [NativeBrowserFact]
  public async Task BrowserExecutesThroughCdpWithoutNodeAndKeepsTabsIndependent()
  {
    var f = new ConnectorFixture("playwright", Environment.GetEnvironmentVariable("SMOKE_NATIVE_BROWSER_BINARY"));
    using var store = new NativeBrowserStore(f.HttpFactory);
    var tools = new BrowserNativeTools(f.Services, store, null!);
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
    async Task<string> Call(string name, Dictionary<string, object>? args = null) => await tools.InvokeAsync(name, args ?? [], timeout.Token);
    try
    {
      await Call("browser_navigate", new() { ["url"] = "about:blank" });
      await Call("browser_evaluate", new() { ["expression"] = "document.body.innerHTML='<label>Nome<input id=\"name\"></label><button>Salvar</button>';document.querySelector('button').onclick=()=>{document.title='Pronto'}; true" });
      Assert.Contains("Salvar", await Call("browser_snapshot"));
      await Call("browser_type", new() { ["selector"] = "#name", ["text"] = "TOTVS" });
      Assert.Contains("TOTVS", await Call("browser_evaluate", new() { ["expression"] = "document.querySelector('#name').value" }));
      await Call("browser_click", new() { ["selector"] = "button" });
      Assert.Contains("Pronto", await Call("browser_evaluate", new() { ["expression"] = "document.title" }));
      Assert.Contains("image/png", await Call("browser_take_screenshot"));
      await Call("browser_tabs", new() { ["action"] = "new" });
      Assert.Equal(2, JsonNode.Parse(await Call("browser_tabs"))!.AsArray().Count);
      await Call("browser_tabs", new() { ["action"] = "close" });
      Assert.Single(JsonNode.Parse(await Call("browser_tabs"))!.AsArray());
      Assert.Contains("Pronto", await Call("browser_evaluate", new() { ["expression"] = "document.title" }));
    }
    finally { await Call("browser_close"); }
  }
}

public sealed class NativeBrowserFactAttribute : FactAttribute
{
  public NativeBrowserFactAttribute() { if (Environment.GetEnvironmentVariable("SMOKE_NATIVE_BROWSER") != "1") Skip = "Defina SMOKE_NATIVE_BROWSER=1 para testar Chrome/Edge instalado."; }
}

internal sealed class ConnectorFixture
{
  public const string Token = "personal-test-token";
  public Guid UserId { get; } = Guid.NewGuid();
  public Guid ProjectId { get; } = Guid.NewGuid();
  public NativeConnectorServices Services { get; }
  public RecordingNativeHttp Handler { get; } = new();
  public HttpClient Http { get; }
  public IHttpClientFactory HttpFactory { get; }
  public ICurrentUserService CurrentUser { get; } = Substitute.For<ICurrentUserService>();
  public IMcpServerRepository Servers { get; } = Substitute.For<IMcpServerRepository>();
  public IMcpCredentialResolver Credentials { get; } = Substitute.For<IMcpCredentialResolver>();
  public McpServer Server { get; }
  public NativeMcpInvocationContext Context { get; } = new();
  public NativeMcpServerContext ServerContext { get; }
  public ProjectSettings Configuration { get; }
  public ConnectorFixture(string key, string? browserPath = null)
  {
    Http = new HttpClient(Handler);
    var factory = Substitute.For<IHttpClientFactory>(); HttpFactory = factory; factory.CreateClient("native-connectors").Returns(Http);
    factory.CreateClient("native-browser-cdp").Returns(_ => new HttpClient());
    var current = CurrentUser; current.UserId.Returns(UserId); current.ActiveProjectId.Returns(ProjectId);
    Server = McpServer.Create(key, "StreamableHttp", NativeMcpConnector.Command(key), "/mcp", environment: browserPath is null ? null : new() { ["NATIVE_BROWSER_EXECUTABLE"] = browserPath });
    ServerContext = new NativeMcpServerContext(key, ProjectId, Server.Environment, key); Context.Server = ServerContext;
    var servers = Servers; servers.GetByNameAsync(key, Arg.Any<CancellationToken>()).Returns(Server);
    Credentials.ResolveAsync(UserId, Server, ProjectId, Arg.Any<CancellationToken>()).Returns(new McpCredentialResolution(new McpCredential(Token, "test", null), null));
    Configuration = new ProjectSettings { ProjectId = ProjectId, DevOps = new DevOpsSettings { Organization = "https://dev.azure.com/totvstfs", Project = "HR-PeopleBudget" } };
    var settings = Substitute.For<IProjectSettingsRepository>(); settings.GetByProjectAsync(ProjectId, Arg.Any<CancellationToken>()).Returns(Configuration);
    Services = new NativeConnectorServices(factory, current, servers, Credentials, settings, Context);
  }
}

internal sealed class RecordingNativeHttp : HttpMessageHandler
{
  public List<(HttpMethod Method, string Url, string Body, AuthenticationHeaderValue? Auth)> Requests { get; } = [];
  public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
  public string Body { get; set; } = "{}";
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    Requests.Add((request.Method, request.RequestUri!.AbsoluteUri, request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken), request.Headers.Authorization));
    return new HttpResponseMessage(Status) { Content = new StringContent(Body, Encoding.UTF8, "application/json") };
  }
}
