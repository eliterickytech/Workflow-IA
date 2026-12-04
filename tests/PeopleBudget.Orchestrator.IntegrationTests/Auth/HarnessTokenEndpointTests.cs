using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.IntegrationTests.Auth;

/// <summary>
/// Token do harness pela API (RIC-277): gera e revoga no vinculo da propria pessoa, e a API
/// recusa o token revogado mesmo com a assinatura valida - o token nao expira, entao sem essa
/// conferencia a revogacao seria so cosmetica.
/// </summary>
[Collection("Integration")]
public class HarnessTokenEndpointTests
{
  private const string InitializeBody =
    """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"teste","version":"1"}}}""";

  private readonly CustomWebApplicationFactory _factory;

  public HarnessTokenEndpointTests(CustomWebApplicationFactory factory) => _factory = factory;

  /// <summary>Token assinado com os parametros que o JwtBearer da API valida; sem <c>exp</c> quando e do harness.</summary>
  private string Sign(Guid userId, Guid projectId, bool harness)
  {
    var validation = _factory.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
      .Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;
    return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
      issuer: validation.ValidIssuer,
      audience: validation.ValidAudience,
      claims:
      [
        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
        new Claim(ClaimTypes.Email, "ricardo@folha"),
        new Claim("projectId", projectId.ToString()),
        new Claim("jti", Guid.NewGuid().ToString()),
      ],
      expires: harness ? null : DateTime.UtcNow.AddMinutes(5),
      signingCredentials: new SigningCredentials(validation.IssuerSigningKey, SecurityAlgorithms.HmacSha256)));
  }

  private async Task<(Guid UserId, Guid ProjectId)> SeedUserAsync()
  {
    using var scope = _factory.Services.CreateScope();
    var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), $"r{Guid.NewGuid():N}@folha", "hash", null, "Ricardo", null);
    var user = User.CreateWithMembership(membership);
    await users.AddAsync(user);
    return (user.Id.Value, membership.ProjectId.Value);
  }

  private async Task SetHashAsync(Guid userId, Guid projectId, string rawToken)
  {
    using var scope = _factory.Services.CreateScope();
    var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
    var user = (await users.GetByIdAsync(new UserId(userId)))!;
    user.MembershipByProject(new ProjectId(projectId))!.SetApiToken("cifrado", HarnessTokenHash.Of(rawToken));
    await users.UpdateAsync(user);
  }

  private HttpClient Client(string bearer)
  {
    var client = _factory.CreateClient();
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
    return client;
  }

  private static HttpRequestMessage Initialize()
  {
    var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
    {
      Content = new StringContent(InitializeBody, Encoding.UTF8, "application/json"),
    };
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
    return request;
  }

  [Fact]
  public async Task GerarERevogar_NoVinculoDaPropriaPessoa()
  {
    var (userId, projectId) = await SeedUserAsync();
    var login = Client(Sign(userId, projectId, harness: false));

    var generated = await (await login.PostAsync("/api/users/me/harness-token", null))
      .Content.ReadFromJsonAsync<HarnessTokenStatusDto>();
    var revoked = await (await login.DeleteAsync("/api/users/me/harness-token"))
      .Content.ReadFromJsonAsync<HarnessTokenStatusDto>();

    Assert.True(generated!.HasToken);
    Assert.Equal(projectId.ToString(), generated.ProjectId);
    Assert.False(revoked!.HasToken);
  }

  [Fact]
  public async Task SemJwtDeLogin_Recusa_MesmoComOEsquemaPadraoAutenticandoTudo()
  {
    var response = await _factory.CreateClient().PostAsync("/api/users/me/harness-token", null);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task TokenDoHarness_ValeEnquantoVigente_EERecusadoDepoisDeRevogado()
  {
    var (userId, projectId) = await SeedUserAsync();
    var harness = Sign(userId, projectId, harness: true);
    await SetHashAsync(userId, projectId, harness);

    var beforeRevoke = await Client(harness).SendAsync(Initialize());
    await Client(Sign(userId, projectId, harness: false)).DeleteAsync("/api/users/me/harness-token");
    var afterRevoke = await Client(harness).SendAsync(Initialize());

    Assert.Equal(HttpStatusCode.OK, beforeRevoke.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, afterRevoke.StatusCode);
  }

  [Fact]
  public async Task TokenDoHarnessSubstituido_ERecusado()
  {
    var (userId, projectId) = await SeedUserAsync();
    var antigo = Sign(userId, projectId, harness: true);
    await SetHashAsync(userId, projectId, Sign(userId, projectId, harness: true));

    var response = await Client(antigo).SendAsync(Initialize());

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }
}
