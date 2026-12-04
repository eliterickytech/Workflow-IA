using System.Text;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.McpServer;

public class McpServerAuthTests
{
  [Fact]
  public void BasicColonBase64_EOFormatoDoAzureDevOps()
  {
    var auth = McpServerAuth.UserToken(envVar: "PERSONAL_ACCESS_TOKEN", encoding: EMcpTokenEncoding.BasicColonBase64);

    Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes(":pat")), auth.Encode("pat"));
  }

  [Fact]
  public void CabecalhoPadrao_EAuthorizationBearer()
  {
    var auth = McpServerAuth.UserToken();

    Assert.Equal("Authorization", auth.HeaderName);
    Assert.Equal("Bearer tok", auth.HeaderValue("tok"));
  }

  [Fact]
  public void EsquemaVazio_MandaSoOToken()
  {
    var auth = McpServerAuth.UserToken(header: "X-Figma-Token", scheme: "");

    Assert.Equal("X-Figma-Token", auth.HeaderName);
    Assert.Equal("tok", auth.HeaderValue("tok"));
  }

  [Fact]
  public void ModoNone_TiraAExigenciaDeToken()
  {
    var server = McpServerAggregate.Create("figma", "StreamableHttp", null, "https://mcp.figma.com/mcp");
    server.SetAuth(McpServerAuth.UserToken());
    Assert.True(server.RequiresUserToken);

    server.SetAuth(McpServerAuth.None());

    Assert.False(server.RequiresUserToken);
    Assert.Null(server.Auth);
  }
}
