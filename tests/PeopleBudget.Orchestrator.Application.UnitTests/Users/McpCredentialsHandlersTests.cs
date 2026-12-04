using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

/// <summary>Configuracao pessoal &gt; MCPs: a lista sai do catalogo (ativos que pedem token) e o
/// teste sobe o servidor com o token sem gravar nada.</summary>
public class McpCredentialsHandlersTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IMcpServerRepository _servers = Substitute.For<IMcpServerRepository>();
  private readonly IIntegrationCredentialProvider _integrations = Substitute.For<IIntegrationCredentialProvider>();
  private readonly ProjectId _project = ProjectId.CreateNew();

  private static McpServerAggregate Server(string name, bool token, bool active = true)
  {
    var server = McpServerAggregate.Create(name, "StreamableHttp", null, $"https://{name}/mcp", isActive: active);
    if (token)
      server.SetAuth(McpServerAuth.UserToken(helpUrl: $"https://{name}/tokens"));
    return server;
  }

  private User UserWith(params UserMcpServerRef[] refs)
  {
    var membership = UserProjectMembership.Create(_project, "dev@totvs.com.br", null, null, "Dev");
    membership.SetMcpServers(refs);
    var user = User.CreateWithMembership(membership);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    return user;
  }

  [Fact]
  public async Task Lista_SoMcpsAtivosQuePedemToken()
  {
    var figma = Server("figma", token: true);
    var postman = Server("postman", token: true, active: false);
    var drawio = Server("drawio", token: false);
    _servers.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { figma, postman, drawio });
    var user = UserWith(UserMcpServerRef.Create(figma.Id, "cifrado", "1234", DateTime.Today.AddDays(30)));

    var rows = await new GetMyMcpCredentialsQueryHandler(_users, _servers, _integrations)
      .Handle(new GetMyMcpCredentialsQuery(user.Id.Value.ToString()), CancellationToken.None);

    var row = Assert.Single(rows);
    Assert.Equal("figma", row.Name);
    Assert.Equal("configured", row.Status);
    Assert.Equal("1234", row.TokenLast4);
    Assert.Equal("https://figma/tokens", row.HelpUrl);
  }

  [Theory]
  [InlineData(30, "configured")]
  [InlineData(5, "expiring")]
  [InlineData(-1, "expired")]
  public void Situacao_PelaValidade(int days, string expected)
  {
    var reference = UserMcpServerRef.Create(new McpServerId(Guid.NewGuid()), "cifrado", "1234", DateTime.Today.AddDays(days));

    Assert.Equal(expected, GetMyMcpCredentialsQueryHandler.StatusOf(reference, false, DateTime.Today));
  }

  [Fact]
  public void SemToken_UsaFallbackOuFicaAusente()
  {
    Assert.Equal("fallback", GetMyMcpCredentialsQueryHandler.StatusOf(null, true, DateTime.Today));
    Assert.Equal("missing", GetMyMcpCredentialsQueryHandler.StatusOf(null, false, DateTime.Today));
  }

  [Fact]
  public async Task Teste_ComTokenDigitado_SobeOServidorComEle()
  {
    var figma = Server("figma", token: true);
    _servers.GetByIdAsync(figma.Id, Arg.Any<CancellationToken>()).Returns(figma);
    var discovery = Substitute.For<IMcpToolDiscovery>();
    discovery.DiscoverAsync("figma", Arg.Any<CancellationToken>(), "token-novo")
      .Returns(new[] { new McpDiscoveredTool("get_metadata", "desc", null) });
    var handler = new TestMyMcpCredentialCommandHandler(_servers, Substitute.For<IMcpCredentialResolver>(), discovery);

    var result = await handler.Handle(
      new TestMyMcpCredentialCommand(Guid.NewGuid().ToString(), figma.Id.Value.ToString(), new TestMcpCredentialRequest("token-novo")),
      CancellationToken.None);

    Assert.True(result.Ok);
  }

  [Fact]
  public async Task Teste_SemTokenNoBanco_NaoSobeOServidor()
  {
    var figma = Server("figma", token: true);
    _servers.GetByIdAsync(figma.Id, Arg.Any<CancellationToken>()).Returns(figma);
    var resolver = Substitute.For<IMcpCredentialResolver>();
    resolver.ResolveAsync(Arg.Any<Guid>(), figma, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(new McpCredentialResolution(null, "O MCP 'figma' precisa do seu token"));
    var discovery = Substitute.For<IMcpToolDiscovery>();

    var result = await new TestMyMcpCredentialCommandHandler(_servers, resolver, discovery).Handle(
      new TestMyMcpCredentialCommand(Guid.NewGuid().ToString(), figma.Id.Value.ToString(), new TestMcpCredentialRequest()),
      CancellationToken.None);

    Assert.False(result.Ok);
    await discovery.DidNotReceiveWithAnyArgs().DiscoverAsync(default!, default, default);
  }

  [Fact]
  public void CadastroAdmin_IdaEVoltaDaEntrega()
  {
    var dto = new McpServerAuthDto("userToken", "PERSONAL_ACCESS_TOKEN", null, null, "basicColonBase64", "azure-devops", "https://x");

    var auth = dto.ToDomain();

    Assert.Equal(EMcpAuthMode.UserToken, auth.Mode);
    Assert.Equal(EMcpTokenEncoding.BasicColonBase64, auth.Encoding);
    Assert.Equal(dto, auth.ToDto());
    Assert.Equal(EMcpAuthMode.None, new McpServerAuthDto("none").ToDomain().Mode);
  }
}
