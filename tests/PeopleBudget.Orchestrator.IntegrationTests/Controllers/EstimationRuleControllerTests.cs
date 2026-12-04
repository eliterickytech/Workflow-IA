using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Singleton da regra de estimativa (/api/admin/estimation-rule). GET aberto a
// qualquer autenticado (retorna o default quando a colecao esta vazia); PUT
// exige role=admin. Token de teste = "api-user" -> PUT retorna 403.
[Collection("Integration")]
public class EstimationRuleControllerTests
{
  private readonly HttpClient _client;

  public EstimationRuleControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task Get_ReturnsOkWithDefaults()
  {
    var response = await _client.GetAsync("/api/admin/estimation-rule");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var rule = await response.Content.ReadFromJsonAsync<EstimationRuleDto>();
    Assert.NotNull(rule);
    Assert.False(string.IsNullOrWhiteSpace(rule!.Unit));
  }

  [Fact]
  public async Task Update_WithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateEstimationRuleRequest(Unit: "hours", HoursPerPoint: 8m);

    var response = await _client.PutAsJsonAsync("/api/admin/estimation-rule", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
