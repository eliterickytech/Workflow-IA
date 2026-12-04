using System.Text.Json;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

public class McpConfigCatalogSyncFamilyTests
{
  [Fact]
  public void PortalMcpUsesItsOwnWorkspaceBridge()
  {
    var root = Directory.GetCurrentDirectory();
    const string url = "https://orchestrator.example/mcp";
    using var configuration = JsonDocument.Parse(HarnessMcpConfigRenderer.RenderMcpJson(root, url));
    var server = Assert.Single(configuration.RootElement.GetProperty("mcpServers").EnumerateObject());
    Assert.Equal("peoplebudget", server.Name);
    Assert.Equal("dotnet", server.Value.GetProperty("command").GetString());
    var args = server.Value.GetProperty("args").EnumerateArray().Select(arg => arg.GetString()).ToArray();
    Assert.EndsWith(HarnessMcpConfigRenderer.ProxyRelativePath, args[0]);
    Assert.Equal(new[] { "mcp-proxy", "--url", url }, args[1..]);
  }
}
