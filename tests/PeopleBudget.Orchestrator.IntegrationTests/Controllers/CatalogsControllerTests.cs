using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao full-stack do CatalogsController.
///
/// GET /api/execution-statuses le a collection execution_statuses (seedada por
/// migration em ambiente real). Nos testes de integracao as migrations NAO rodam,
/// entao a collection esta vazia e o endpoint devolve 200 com uma lista vazia — o
/// contrato (200 + IReadOnlyList<CatalogItemDto>) e o que validamos aqui.
/// </summary>
[Collection("Integration")]
public class CatalogsControllerTests
{
  private readonly HttpClient _client;

  public CatalogsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task ListExecutionStatuses_ReturnsOkAndList()
  {
    var response = await _client.GetAsync("/api/execution-statuses");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var statuses = await response.Content.ReadFromJsonAsync<List<CatalogItemDto>>();
    Assert.NotNull(statuses);
  }
}
