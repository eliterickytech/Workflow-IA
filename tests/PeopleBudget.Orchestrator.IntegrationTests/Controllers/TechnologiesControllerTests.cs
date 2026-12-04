using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Catalogo de tecnologias (/api/technologies). List/GetById abertos;
// Create/Update/Delete exigem role=admin. Token de teste = "api-user" -> 403.
[Collection("Integration")]
public class TechnologiesControllerTests
{
  private readonly HttpClient _client;

  public TechnologiesControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/technologies");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var technologies = await response.Content.ReadFromJsonAsync<List<TechnologyDto>>();
    Assert.NotNull(technologies);
  }

  [Fact]
  public async Task GetById_WhenNotFound_Returns404()
  {
    var response = await _client.GetAsync($"/api/technologies/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Create_WithoutAdmin_ReturnsForbidden()
  {
    var request = new CreateTechnologyRequest(".NET", "Plataforma .NET");

    var response = await _client.PostAsJsonAsync("/api/technologies", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Update_WithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateTechnologyRequest(Name: ".NET 9");

    var response = await _client.PutAsJsonAsync($"/api/technologies/{Guid.NewGuid()}", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Delete_WithoutAdmin_ReturnsForbidden()
  {
    var response = await _client.DeleteAsync($"/api/technologies/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
