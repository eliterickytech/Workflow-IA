using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Gestao de usuarios (/api/users). O token de teste tem role "api-user" e NAO
// carrega claim de identificador (NameIdentifier/sub), portanto:
//  - List: aberto a autenticados -> 200.
//  - Endpoints "me/*": sem id no token -> 401 Unauthorized.
//  - GetById/Create/Update/AdminReset/Unlock/Delete: exigem admin -> 403.
//  - ChangePassword: exige que o id do path == id do token; sem id -> 403.
[Collection("Integration")]
public class UsersControllerTests
{
  private readonly HttpClient _client;

  public UsersControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOkPagedResult()
  {
    var response = await _client.GetAsync("/api/users");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var paged = await response.Content.ReadFromJsonAsync<PagedResult<UserDto>>();
    Assert.NotNull(paged);
    Assert.NotNull(paged!.Items);
  }

  [Fact]
  public async Task GetMe_WithoutSubjectClaim_ReturnsUnauthorized()
  {
    var response = await _client.GetAsync("/api/users/me");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task GetMyProjects_WithoutSubjectClaim_ReturnsUnauthorized()
  {
    var response = await _client.GetAsync("/api/users/me/projects");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task GetMySettings_WithoutSubjectClaim_ReturnsUnauthorized()
  {
    var response = await _client.GetAsync("/api/users/me/settings");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task UpdateMySettings_WithoutSubjectClaim_ReturnsUnauthorized()
  {
    var request = new UpdateUserSettingsRequest();

    var response = await _client.PutAsJsonAsync("/api/users/me/settings", request);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task TestConnection_WithoutSubjectClaim_ReturnsUnauthorized()
  {
    var request = new TestConnectionRequest("tracker", "jira", "user@totvs.com.br");

    var response = await _client.PostAsJsonAsync("/api/users/me/settings/test-connection", request);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task GetById_WithoutAdminOrOwnership_ReturnsForbidden()
  {
    var response = await _client.GetAsync($"/api/users/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Create_WithoutAdmin_ReturnsForbidden()
  {
    var request = new CreateUserRequest("novo@totvs.com.br", "Novo Usuario");

    var response = await _client.PostAsJsonAsync("/api/users", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Update_WithoutAdmin_ReturnsForbidden()
  {
    var request = new UpdateUserRequest(DisplayName: "Nome Alterado");

    var response = await _client.PutAsJsonAsync($"/api/users/{Guid.NewGuid()}", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task ChangePassword_WhenNotOwner_ReturnsForbidden()
  {
    // id do path diferente do id do token (token sem id) -> Forbid.
    var request = new ChangePasswordRequest("SenhaAtual1", "SenhaNova12345");

    var response = await _client.PutAsJsonAsync($"/api/users/{Guid.NewGuid()}/password", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task AdminResetPassword_WithoutAdmin_ReturnsForbidden()
  {
    var request = new AdminResetPasswordRequest("SenhaNova12345");

    var response = await _client.PostAsJsonAsync(
      $"/api/users/{Guid.NewGuid()}/password/admin-reset", request);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Unlock_WithoutAdmin_ReturnsForbidden()
  {
    var response = await _client.PostAsync($"/api/users/{Guid.NewGuid()}/unlock", content: null);

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Delete_WithoutAdmin_ReturnsForbidden()
  {
    var response = await _client.DeleteAsync($"/api/users/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
