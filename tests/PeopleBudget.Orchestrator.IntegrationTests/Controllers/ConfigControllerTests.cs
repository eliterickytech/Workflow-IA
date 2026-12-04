using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>Cobre GET /api/config (RIC-99, frente 1: ConfigController passou a
/// resolver o projeto via MediatR, sem repositorio).</summary>
[Collection("Integration")]
public class ConfigControllerTests
{
  private readonly HttpClient _client;

  public ConfigControllerTests(CustomWebApplicationFactory factory) => _client = factory.CreateClient();

  [Fact]
  public async Task Get_ReturnsEnvironment()
  {
    var response = await _client.GetAsync("/api/config");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var config = await response.Content.ReadFromJsonAsync<AppConfigDto>();
    Assert.NotNull(config);
    Assert.Equal("Development", config!.Environment);
  }
}
