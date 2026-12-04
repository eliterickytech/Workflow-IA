using Microsoft.AspNetCore.Http;
using PeopleBudget.Orchestrator.Web.Authorization;

namespace PeopleBudget.Orchestrator.IntegrationTests.Authorization;

/// <summary>
/// Com o bypass de desenvolvimento ligado, quem manda Bearer entra com a propria identidade
/// (RIC-277). Sem isso o login do Portal voltava para a tela de login: a API ignorava o token e
/// respondia como o usuario ficticio, que nao tem id.
/// </summary>
public class DevAuthSchemeSelectorTests
{
  private static string Select(Action<HttpContext> arrange)
  {
    var context = new DefaultHttpContext();
    arrange(context);
    return DevAuthSchemeSelector.Select(context, "Bearer");
  }

  [Fact]
  public void ComBearer_UsaOJwt()
    => Assert.Equal("Bearer", Select(c => c.Request.Headers.Authorization = "Bearer abc.def.ghi"));

  [Fact]
  public void ComTokenNaQuery_UsaOJwt_ParaOSignalR()
    => Assert.Equal("Bearer", Select(c => c.Request.QueryString = new QueryString("?access_token=abc")));

  [Theory]
  [InlineData("")]
  [InlineData("Bearer ")]
  [InlineData("Basic abc")]
  public void SemBearer_UsaOBypass(string header)
    => Assert.Equal(DevBypassAuthenticationHandler.SchemeName, Select(c => c.Request.Headers.Authorization = header));
}
