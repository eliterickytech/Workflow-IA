using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Singleton de configuracao de ROI (/api/admin/roi-settings). GET aberto a
// qualquer autenticado (fallback do appsettings quando a colecao esta vazia);
// PUT exige role=admin. Token de teste = "api-user" -> PUT retorna 403.
[Collection("Integration")]
public class RoiSettingsControllerTests
{
  private readonly HttpClient _client;

  public RoiSettingsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task Get_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/admin/roi-settings");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var settings = await response.Content.ReadFromJsonAsync<RoiSettingsDto>();
    Assert.NotNull(settings);
    Assert.NotNull(settings!.ManualHoursPerWorkflow);
  }

  [Fact]
  public async Task Update_WithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateRoiSettingsRequest(
      HourlyRateUsd: 50m,
      ManualHoursPerWorkflow: new Dictionary<string, decimal> { ["basic"] = 4m });

    var response = await _client.PutAsJsonAsync("/api/admin/roi-settings", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
