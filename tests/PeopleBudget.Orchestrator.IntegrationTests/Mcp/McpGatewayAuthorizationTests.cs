using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PeopleBudget.Orchestrator.Web.Authorization;

namespace PeopleBudget.Orchestrator.IntegrationTests.Mcp;

/// <summary>
/// O gateway MCP exige o JWT do login mesmo quando o esquema padrao autentica tudo (RIC-275,
/// item 5.3). Esta fabrica troca o esquema padrao por um que aceita qualquer requisicao - o
/// mesmo efeito do bypass <c>DevAuth</c> -, entao o teste prova que o <c>/mcp</c> nao depende
/// do esquema padrao.
/// </summary>
[Collection("Integration")]
public class McpGatewayAuthorizationTests
{
  private const string InitializeBody =
    """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"teste","version":"1"}}}""";

  private readonly CustomWebApplicationFactory _factory;

  public McpGatewayAuthorizationTests(CustomWebApplicationFactory factory) => _factory = factory;

  private static HttpRequestMessage Initialize(string? bearer)
  {
    var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
    {
      Content = new StringContent(InitializeBody, Encoding.UTF8, "application/json"),
    };
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
    if (bearer is not null)
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
    return request;
  }

  [Fact]
  public async Task SemToken_Recusa_MesmoComOEsquemaPadraoAutenticandoTudo()
  {
    var response = await _factory.CreateClient().SendAsync(Initialize(bearer: null));

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task TokenInvalido_Recusa()
  {
    var response = await _factory.CreateClient().SendAsync(Initialize("nao-e-um-jwt"));

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  /// <summary>
  /// Token assinado com os mesmos parametros que o JwtBearer da API valida. Lidos do proprio
  /// JwtBearerOptions: na fabrica de teste a configuracao em memoria chega ao IOptions do emissor
  /// mas nao ao JwtBearer, montado antes no Program.cs; emitir pelo servico daria chaves diferentes.
  /// </summary>
  [Fact]
  public async Task JwtValido_Entra()
  {
    var validation = _factory.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
      .Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;
    var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
      issuer: validation.ValidIssuer,
      audience: validation.ValidAudience,
      claims: [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim(ClaimTypes.Email, "dev@local")],
      expires: DateTime.UtcNow.AddMinutes(5),
      signingCredentials: new SigningCredentials(validation.IssuerSigningKey, SecurityAlgorithms.HmacSha256)));

    var response = await _factory.CreateClient().SendAsync(Initialize(token));

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }

  [Fact]
  public void EsquemaDaPolitica_EOJwtBearer()
    => Assert.Equal(JwtBearerDefaults.AuthenticationScheme, McpGatewayAuthorization.JwtScheme);
}
