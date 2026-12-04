using System.Net;
using System.Net.Http.Json;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Tool server interno "orchestrator_db_read" (leitura read-only do Mongo do orquestrador),
// consumido pelos agentes. Puro Mongo: list_collections/find/count operam mesmo em base
// vazia. Colecoes sensiveis (users/api_keys/secrets) sao bloqueadas: o servico lanca
// InvalidOperationException, que hoje o GlobalExceptionHandler mapeia para 500.
[Collection("Integration")]
public class InternalDatabaseToolsControllerTests
{
  private readonly HttpClient _client;

  public InternalDatabaseToolsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task ListTools_ReturnsOrchestratorDbRead()
  {
    var response = await _client.GetAsync("/api/toolservers/database/tools");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var tools = await response.Content.ReadFromJsonAsync<List<string>>();
    Assert.NotNull(tools);
    Assert.Contains("orchestrator_db_read", tools!);
  }

  [Fact]
  public async Task Invoke_MissingOperation_ReturnsBadRequest()
  {
    var response = await _client.PostAsJsonAsync(
      "/api/toolservers/database/tools/orchestrator_db_read",
      new { operation = "" });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Invoke_UnsupportedOperation_ReturnsBadRequest()
  {
    var response = await _client.PostAsJsonAsync(
      "/api/toolservers/database/tools/orchestrator_db_read",
      new { operation = "drop_everything" });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Invoke_ListCollections_ReturnsOk()
  {
    var response = await _client.PostAsJsonAsync(
      "/api/toolservers/database/tools/orchestrator_db_read",
      new { operation = "list_collections" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("list_collections", body);
  }

  [Fact]
  public async Task Invoke_Count_OnAllowedCollection_ReturnsOk()
  {
    // Count em colecao inexistente/vazia retorna 0 (sem erro).
    var response = await _client.PostAsJsonAsync(
      "/api/toolservers/database/tools/orchestrator_db_read",
      new { operation = "count", collection = "projects" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("count", body);
  }

  [Fact]
  public async Task Invoke_Find_OnAllowedCollection_ReturnsOk()
  {
    var response = await _client.PostAsJsonAsync(
      "/api/toolservers/database/tools/orchestrator_db_read",
      new { operation = "find", collection = "projects", limit = 5 });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("documents", body);
  }

  [Fact]
  public async Task Invoke_RestrictedCollection_ReturnsServerError()
  {
    // Comportamento atual: colecao restrita lanca InvalidOperationException -> 500.
    var response = await _client.PostAsJsonAsync(
      "/api/toolservers/database/tools/orchestrator_db_read",
      new { operation = "count", collection = "users" });

    Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
  }
}
