using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

// A fabrica resolve o servidor por nome e despacha pelo Transport cadastrado
// (stdio vs HTTP). Usamos servidores "sem comando"/"sem URL" para que cada
// transporte curto-circuite sem tocar o mundo externo, provando o roteamento.
public class MCPClientFactoryTests
{
  private readonly IMcpServerRepository _serverRepo = Substitute.For<IMcpServerRepository>();

  private MCPClientFactory NewFactory()
  {
    var transport = new InProcessMcpTransportClient(new ServiceCollection().AddSingleton<INativeMcpToolHost>(new NativeOrchestratorMcpToolHost([])).BuildServiceProvider());
    return new MCPClientFactory(
      _serverRepo, transport, Substitute.For<ISecretProtector>(), Substitute.For<ILogger<MCPClientFactory>>());
  }

  [Fact]
  public async Task InvokeToolOnServerAsync_WhenServerNotFound_ReturnsNotFoundResult()
  {
    _serverRepo.GetByNameAsync("ghost", Arg.Any<CancellationToken>()).Returns((McpServerAggregate?)null);

    var result = await NewFactory().InvokeToolOnServerAsync(
      "ghost", "tool", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("was not found", result.Error, StringComparison.OrdinalIgnoreCase);
    Assert.Equal("ghost", result.ServerName);
    Assert.Equal("tool", result.ToolName);
  }

  [Fact]
  public async Task InvokeToolOnServerAsync_StdioTransport_RejectsExternalProcess()
  {
    _serverRepo.GetByNameAsync("srv", Arg.Any<CancellationToken>())
      .Returns(McpServerAggregate.Create("srv", "stdio", command: "npx"));

    var result = await NewFactory().InvokeToolOnServerAsync(
      "srv", "tool", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("externos nao sao executados", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task InvokeToolOnServerAsync_HttpTransport_RejectsExternalMcpServer()
  {
    // Sem ServerUrl: se o roteamento cair no stdio, o erro seria "no command
    // configured"; o "no server URL configured" prova que foi ao HttpMCPClient.
    _serverRepo.GetByNameAsync("remote", Arg.Any<CancellationToken>())
      .Returns(McpServerAggregate.Create("remote", "StreamableHttp", command: null));

    var result = await NewFactory().InvokeToolOnServerAsync(
      "remote", "tool", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("externos nao sao executados", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Theory]
  [InlineData(null, "stdio")]
  [InlineData("", "stdio")]
  [InlineData("stdio", "stdio")]
  [InlineData("Stdio", "stdio")]
  [InlineData("StreamableHttp", "http")]
  [InlineData("Sse", "http")]
  [InlineData("Http", "http")]
  public void ResolveTransportKind_MapsTransportToClientKind(string? transport, string expected)
  {
    Assert.Equal(expected, MCPClientFactory.ResolveTransportKind(transport));
  }

  // ==== Enforcement do Portal: servidor inativo e tool desabilitada ====

  [Fact]
  public async Task InvokeToolOnServerAsync_InactiveServer_IsBlocked()
  {
    var server = McpServerAggregate.Create("srv", "stdio", "node app.js");
    server.Deactivate();
    _serverRepo.GetByNameAsync("srv", Arg.Any<CancellationToken>()).Returns(server);

    var result = await NewFactory().InvokeToolOnServerAsync(
      "srv", "tool", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("is not active", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task InvokeToolOnServerAsync_DisabledTool_IsBlocked()
  {
    var server = McpServerAggregate.Create("srv", "stdio", "node app.js");
    var tool = server.AddTool("read_file", null);
    server.SetToolEnabled(tool.Id, false);
    _serverRepo.GetByNameAsync("srv", Arg.Any<CancellationToken>()).Returns(server);

    var result = await NewFactory().InvokeToolOnServerAsync(
      "srv", "read_file", new Dictionary<string, object>());

    Assert.False(result.Success);
    Assert.Contains("is disabled", result.Error, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task DiscoverToolsOnServerAsync_InactiveServer_IsAllowed()
  {
    // A ativacao no Portal faz o handshake ANTES de ativar o servidor â€” o
    // discovery nao pode ser bloqueado pelo IsActive. Sem comando, o stdio
    // curto-circuita e devolve vazio sem erro.
    var server = McpServerAggregate.Create("srv", "StreamableHttp", command: "{ORCHESTRATOR_NATIVE}", serverUrl: "/mcp");
    server.Deactivate();
    _serverRepo.GetByNameAsync("srv", Arg.Any<CancellationToken>()).Returns(server);

    var tools = await NewFactory().DiscoverToolsOnServerAsync("srv");

    Assert.Empty(tools);
  }
}
