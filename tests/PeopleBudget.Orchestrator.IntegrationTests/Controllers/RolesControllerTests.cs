using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Catalogo de funcoes (/api/roles). List e GetById sao abertos a qualquer
// usuario autenticado; Create/Update/Delete exigem role=admin. O token de teste
// tem role "api-user", entao as mutacoes retornam 403 (a checagem IsAdmin ocorre
// ANTES da validacao do corpo, portanto o caminho 400 fica inacessivel aqui).
[Collection("Integration")]
public class RolesControllerTests
{
  private readonly HttpClient _client;

  public RolesControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/roles");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var roles = await response.Content.ReadFromJsonAsync<List<RoleDto>>();
    Assert.NotNull(roles);
  }

  [Fact]
  public async Task GetById_WhenNotFound_Returns404()
  {
    // Guid valido inexistente: o handler lanca DomainException e o controller
    // traduz para 404 (id invalido cairia em FormatException/500, por isso um Guid).
    var response = await _client.GetAsync($"/api/roles/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Create_WithoutAdmin_ReturnsForbidden()
  {
    var request = new CreateRoleRequest("Gestor", "Papel de gestao");

    var response = await _client.PostAsJsonAsync("/api/roles", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Update_WithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateRoleRequest(Name: "Gestor Senior");

    var response = await _client.PutAsJsonAsync($"/api/roles/{Guid.NewGuid()}", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Delete_WithoutAdmin_ReturnsForbidden()
  {
    var response = await _client.DeleteAsync($"/api/roles/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
