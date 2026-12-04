using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

public class DatadogRumClientTests
{
  private readonly IMcpServerRepository _servers = Substitute.For<IMcpServerRepository>();
  private readonly IMcpCredentialResolver _credentials = Substitute.For<IMcpCredentialResolver>();
  private readonly IMcpTransportClient _transport = Substitute.For<IMcpTransportClient>();
  private readonly IMCPClient _client = Substitute.For<IMCPClient>();
  private readonly Guid _project = Guid.NewGuid();
  private DatadogRumClient Client => new(_servers, _credentials, _transport, _client);

  private McpServer Server()
  {
    var server = McpServer.Create("datadog", "http", null, "https://mcp.datadoghq.com/api/unstable/mcp-server/mcp");
    server.AddTool(DatadogRumClient.SearchTool, "RUM");
    server.AddTool(DatadogRumClient.CountTool, "Count");
    _servers.GetByNameAsync("datadog", Arg.Any<CancellationToken>()).Returns(server);
    return server;
  }

  [Fact]
  public async Task HandshakeUsesOnlyTheRequestingUsersDatabaseCredential()
  {
    var server = Server();
    var user = Guid.NewGuid();
    _credentials.ResolveAsync(user, server, _project, Arg.Any<CancellationToken>())
      .Returns(new McpCredentialResolution(new McpCredential("fake-user-token", "mcp", null), null));
    _transport.ListToolsAsync(server, "fake-user-token", Arg.Any<CancellationToken>()).Returns(
      new[] { new McpDiscoveredTool(DatadogRumClient.SearchTool, ""), new McpDiscoveredTool(DatadogRumClient.CountTool, "") });
    await Client.EnsureReadyAsync(user, _project, default);
    await _credentials.Received(1).ResolveAsync(user, server, _project, Arg.Any<CancellationToken>());
    await _transport.Received(1).ListToolsAsync(server, "fake-user-token", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task MissingDatabaseTokenDoesNotUseAnyFallbackOrConnect()
  {
    var server = Server();
    _credentials.ResolveAsync(Arg.Any<Guid>(), server, _project, Arg.Any<CancellationToken>())
      .Returns(new McpCredentialResolution(null, "Cadastre o token no Portal"));
    await Assert.ThrowsAsync<DomainException>(() => Client.EnsureReadyAsync(Guid.NewGuid(), _project, default));
    await _transport.DidNotReceiveWithAnyArgs().ListToolsAsync(default!, default, default);
  }

  [Fact]
  public async Task ExecutionUsesTheMultiagentMcpPipelineWithExplicitUserProjectAndReadOnlyScope()
  {
    var user = Guid.NewGuid();
    _client.InvokeToolAsync(DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext>()).Returns(new MCPToolResult(true, "{\"events\":[]}"));
    await Client.CallAsync(user, _project, DatadogRumClient.SearchTool, new(), default);
    await _client.Received(1).InvokeToolAsync(DatadogRumClient.SearchTool, Arg.Any<Dictionary<string, object>>(),
      Arg.Any<CancellationToken>(), Arg.Is<MCPInvocationContext>(c => c.UserId!.Value == user && c.ProjectId == _project
        && !c.AllowWrite && c.AllowedServers!.Single() == "datadog"));
    await Assert.ThrowsAsync<DomainException>(() => Client.CallAsync(user, _project, "create_datadog_monitor", new(), default));
  }
}
