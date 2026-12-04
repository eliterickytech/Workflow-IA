using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Catalogo de squads (/api/squads). List/GetById abertos; Create/Update/Delete
// exigem role=admin. Token de teste = "api-user" -> mutacoes retornam 403.
[Collection("Integration")]
public class SquadsControllerTests
{
  private readonly HttpClient _client;

  public SquadsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/squads");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var squads = await response.Content.ReadFromJsonAsync<List<SquadDto>>();
    Assert.NotNull(squads);
  }

  [Fact]
  public async Task GetById_WhenNotFound_Returns404()
  {
    var response = await _client.GetAsync($"/api/squads/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Create_WithoutAdmin_ReturnsForbidden()
  {
    var request = new CreateSquadRequest("Squad Alpha", "squad-alpha", "Equipe alpha");

    var response = await _client.PostAsJsonAsync("/api/squads", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Update_WithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateSquadRequest(Name: "Squad Beta");

    var response = await _client.PutAsJsonAsync($"/api/squads/{Guid.NewGuid()}", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Update_ProjectWithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateSquadRequest(ProjectId: Guid.NewGuid().ToString());

    var response = await _client.PutAsJsonAsync($"/api/squads/{Guid.NewGuid()}", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Delete_WithoutAdmin_ReturnsForbidden()
  {
    var response = await _client.DeleteAsync($"/api/squads/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
