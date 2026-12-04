using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.IntegrationTests.Mcp;

// Valida descoberta do catalogo compilado; nao e homologacao dos fornecedores.
public class McpServerCatalogSmokeTests
{
  [Theory]
  [InlineData("azure-devops", "repo_pull_request_write")]
  [InlineData("datadog", "search_datadog_rum_events")]
  [InlineData("figma", "get_design_context")]
  [InlineData("microsoft-learn", "microsoft_docs_search")]
  [InlineData("playwright", "browser_snapshot")]
  [InlineData("drawio", "open_drawio_xml")]
  [InlineData("markitdown", "convert_to_markdown")]
  public async Task NativeCatalogDiscoveryIsScopedAndDoesNotRequireProcesses(string key, string name)
  {
    var sets = NativeConnectorCatalog.All.Select(pair => new CatalogSet(pair.Value));
    using var services = new ServiceCollection().AddSingleton<INativeMcpToolHost>(new NativeOrchestratorMcpToolHost(sets)).BuildServiceProvider();
    var server = McpServerAggregate.Create(key, "StreamableHttp", NativeMcpConnector.Command(key), "/mcp");
    var tools = await new InProcessMcpTransportClient(services).ListToolsAsync(server);
    Assert.Contains(tools, tool => tool.Name == name);
    Assert.Equal(NativeConnectorCatalog.All[key].Count, tools.Count);
    Assert.All(tools, tool => Assert.Contains(NativeConnectorCatalog.All[key], own => own.Name == tool.Name));
  }
  private sealed class CatalogSet(IReadOnlyList<NativeMcpTool> tools) : INativeMcpToolSet
  {
    public IReadOnlyList<NativeMcpTool> Tools => tools;
    public bool Handles(string name) => tools.Any(tool => tool.Name == name);
    public Task<string> InvokeAsync(string name, IReadOnlyDictionary<string, object> args, CancellationToken ct = default) => throw new NotSupportedException("Teste de descoberta apenas.");
  }
}
