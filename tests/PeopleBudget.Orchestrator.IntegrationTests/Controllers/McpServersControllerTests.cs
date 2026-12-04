using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Catalogo de servidores MCP (/api/mcp/servers). Sem gate de admin: qualquer
// autenticado faz o CRUD completo + gestao de tools. Erros de dominio (nome
// duplicado, servidor inexistente) sobem como DomainException base e viram 422
// no GlobalExceptionHandler (nao ha *NotFoundException dedicada para MCP).
[Collection("Integration")]
public class McpServersControllerTests
{
  private readonly HttpClient _client;

  public McpServersControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  private static CreateMcpServerRequest NewCreateRequest(string name) =>
    new(name, "StreamableHttp", ServerUrl: "/mcp", Command: "{ORCHESTRATOR_NATIVE}:azure-devops", Args: new List<string>());

  [Theory]
  [InlineData("stdio", "npx", null)]
  [InlineData("StreamableHttp", null, "https://external.invalid/mcp")]
  public async Task Create_RejectsExternalMcp(string transport, string? command, string? url)
  {
    var response = await _client.PostAsJsonAsync("/api/mcp/servers", new CreateMcpServerRequest("rejected-external", transport, ServerUrl: url, Command: command));
    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }

  [Fact]
  public async Task Implementations_ResolvesNativeHostAndAdvertisesOnlyApiGateway()
  {
    var response = await _client.GetAsync("/api/mcp/servers/implementations");
    response.EnsureSuccessStatusCode();
    using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    Assert.Contains(json.RootElement.EnumerateArray(), x => x.GetProperty("key").GetString() == "azure-devops");
    Assert.All(json.RootElement.EnumerateArray(), x => Assert.Equal("/mcp", x.GetProperty("serverUrl").GetString()));
  }

  [Fact]
  public async Task List_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/mcp/servers");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var servers = await response.Content.ReadFromJsonAsync<List<McpServerDto>>();
    Assert.NotNull(servers);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    var request = NewCreateRequest("mcp-create");

    var response = await _client.PostAsJsonAsync("/api/mcp/servers", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var server = await response.Content.ReadFromJsonAsync<McpServerDto>();
    Assert.NotNull(server);
    Assert.Equal("mcp-create", server!.Name);
    Assert.Equal("StreamableHttp", server.Transport);
    Assert.True(server.IsActive);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsServer()
  {
    var createResponse = await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-getbyid"));
    var created = await createResponse.Content.ReadFromJsonAsync<McpServerDto>();

    var getResponse = await _client.GetAsync($"/api/mcp/servers/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var server = await getResponse.Content.ReadFromJsonAsync<McpServerDto>();
    Assert.Equal(created.Id, server!.Id);
  }

  [Fact]
  public async Task Update_AfterCreate_ReturnsOk()
  {
    var createResponse = await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-update"));
    var created = await createResponse.Content.ReadFromJsonAsync<McpServerDto>();

    var updateRequest = new UpdateMcpServerRequest(
      "mcp-update-renamed", "StreamableHttp", ServerUrl: "/mcp", Command: "{ORCHESTRATOR_NATIVE}:azure-devops");

    var updateResponse = await _client.PutAsJsonAsync($"/api/mcp/servers/{created!.Id}", updateRequest);

    Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
    var updated = await updateResponse.Content.ReadFromJsonAsync<McpServerDto>();
    Assert.Equal("mcp-update-renamed", updated!.Name);
    Assert.Equal("StreamableHttp", updated.Transport);
  }

  [Fact]
  public async Task Deactivate_AfterCreate_ReturnsOkAndInactive()
  {
    var createResponse = await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-deactivate"));
    var created = await createResponse.Content.ReadFromJsonAsync<McpServerDto>();

    var deleteResponse = await _client.DeleteAsync($"/api/mcp/servers/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    var deactivated = await deleteResponse.Content.ReadFromJsonAsync<McpServerDto>();
    Assert.False(deactivated!.IsActive);
  }

  [Fact]
  public async Task AddTool_AfterCreate_ReturnsServerWithTool()
  {
    var createResponse = await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-addtool"));
    var created = await createResponse.Content.ReadFromJsonAsync<McpServerDto>();

    var toolRequest = new AddMcpToolRequest("search", "Busca semantica");
    var response = await _client.PostAsJsonAsync($"/api/mcp/servers/{created!.Id}/tools", toolRequest);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var server = await response.Content.ReadFromJsonAsync<McpServerDto>();
    Assert.Contains(server!.Tools, t => t.Name == "search");
  }

  [Fact]
  public async Task RemoveTool_AfterAddTool_ReturnsOk()
  {
    var createResponse = await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-removetool"));
    var created = await createResponse.Content.ReadFromJsonAsync<McpServerDto>();

    var addResponse = await _client.PostAsJsonAsync(
      $"/api/mcp/servers/{created!.Id}/tools", new AddMcpToolRequest("fetch", null));
    var withTool = await addResponse.Content.ReadFromJsonAsync<McpServerDto>();
    var toolId = withTool!.Tools.First(t => t.Name == "fetch").Id;

    var removeResponse = await _client.DeleteAsync($"/api/mcp/servers/{created.Id}/tools/{toolId}");

    Assert.Equal(HttpStatusCode.OK, removeResponse.StatusCode);
    var server = await removeResponse.Content.ReadFromJsonAsync<McpServerDto>();
    Assert.DoesNotContain(server!.Tools, t => t.Id == toolId);
  }

  [Fact]
  public async Task Create_WithDuplicateName_ReturnsUnprocessableEntity()
  {
    // Primeira criacao ok; a segunda com o mesmo nome lanca DomainException -> 422.
    await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-dup"));

    var response = await _client.PostAsJsonAsync("/api/mcp/servers", NewCreateRequest("mcp-dup"));

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }

  [Fact]
  public async Task GetById_WhenNotFound_ReturnsUnprocessableEntity()
  {
    // Guid valido inexistente -> DomainException base -> 422 (nao ha NotFound MCP).
    var response = await _client.GetAsync($"/api/mcp/servers/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }
}
