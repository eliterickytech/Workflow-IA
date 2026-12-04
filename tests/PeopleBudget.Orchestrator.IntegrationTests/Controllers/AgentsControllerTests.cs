using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

[Collection("Integration")]
public class AgentsControllerTests
{
  private readonly HttpClient _client;

  public AgentsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync("/api/agents");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var agents = await response.Content.ReadFromJsonAsync<List<AgentDto>>();
    Assert.NotNull(agents);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    var request = new CreateAgentRequest("Test Agent", "Test description");

    var response = await _client.PostAsJsonAsync("/api/agents", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var agent = await response.Content.ReadFromJsonAsync<AgentDto>();
    Assert.NotNull(agent);
    Assert.Equal("Test Agent", agent!.Name);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsAgent()
  {
    var request = new CreateAgentRequest("GetById Agent", "Get by ID test");

    var createResponse = await _client.PostAsJsonAsync("/api/agents", request);
    var created = await createResponse.Content.ReadFromJsonAsync<AgentDto>();

    var getResponse = await _client.GetAsync($"/api/agents/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var agent = await getResponse.Content.ReadFromJsonAsync<AgentDto>();
    Assert.Equal(created.Id, agent!.Id);
  }

  [Fact]
  public async Task Update_ReturnsOk()
  {
    var createRequest = new CreateAgentRequest("Update Agent", "Before update");

    var createResponse = await _client.PostAsJsonAsync("/api/agents", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<AgentDto>();

    var updateRequest = new UpdateAgentRequest("Updated Agent", "After update");

    var updateResponse = await _client.PutAsJsonAsync(
      $"/api/agents/{created!.Id}", updateRequest);

    Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
    var updated = await updateResponse.Content.ReadFromJsonAsync<AgentDto>();
    Assert.Equal("Updated Agent", updated!.Name);
  }

  [Fact]
  public async Task Deactivate_ReturnsOk()
  {
    var createRequest = new CreateAgentRequest("Deactivate Agent", "To deactivate");

    var createResponse = await _client.PostAsJsonAsync("/api/agents", createRequest);
    var created = await createResponse.Content.ReadFromJsonAsync<AgentDto>();

    var deleteResponse = await _client.DeleteAsync($"/api/agents/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    var deactivated = await deleteResponse.Content.ReadFromJsonAsync<AgentDto>();
    Assert.False(deactivated!.IsActive);
  }

  // RIC-73: agente autocontido — outputs[] e knowledgeScopes[] editaveis via API.

  [Fact]
  public async Task ReplaceOutputs_ReturnsOkAndPersists()
  {
    var createResponse = await _client.PostAsJsonAsync(
      "/api/agents", new CreateAgentRequest("Outputs Agent", "Outputs test"));
    var created = await createResponse.Content.ReadFromJsonAsync<AgentDto>();

    var request = new ReplaceAgentOutputsRequest(new List<AgentOutputDto>
    {
      new("spec.md", "documentation", true, "Especificacao"),
      new("plan.md", "documentation", false, "Plano"),
    });

    var response = await _client.PutAsJsonAsync($"/api/agents/{created!.Id}/outputs", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var updated = await response.Content.ReadFromJsonAsync<AgentDto>();
    Assert.NotNull(updated!.Outputs);
    Assert.Equal(2, updated.Outputs!.Count);

    var reread = await _client.GetFromJsonAsync<AgentDto>($"/api/agents/{created.Id}");
    Assert.Equal(2, reread!.Outputs!.Count);
    Assert.Contains(reread.Outputs, o => o.Name == "spec.md" && o.Required);
  }

  [Fact]
  public async Task ReplaceKnowledgeScopes_ReturnsOkAndPersists()
  {
    var createResponse = await _client.PostAsJsonAsync(
      "/api/agents", new CreateAgentRequest("Knowledge Agent", "Knowledge test"));
    var created = await createResponse.Content.ReadFromJsonAsync<AgentDto>();

    var request = new ReplaceAgentKnowledgeScopesRequest(
      new List<string> { "business_rules", "activity_outputs" });

    var response = await _client.PutAsJsonAsync($"/api/agents/{created!.Id}/knowledge-scopes", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var reread = await _client.GetFromJsonAsync<AgentDto>($"/api/agents/{created.Id}");
    Assert.Equal(new[] { "business_rules", "activity_outputs" }, reread!.KnowledgeScopes);
  }
}
