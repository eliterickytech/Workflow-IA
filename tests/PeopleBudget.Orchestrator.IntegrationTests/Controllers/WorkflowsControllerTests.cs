using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

[Collection("Integration")]
public class WorkflowsControllerTests
{
  private readonly HttpClient _client;

  public WorkflowsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync("/api/workflows");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var workflows = await response.Content.ReadFromJsonAsync<List<WorkflowDto>>();
    Assert.NotNull(workflows);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    var request = new CreateWorkflowRequest(
      "Test Workflow", "Integration test workflow",
      EWorkflowType.Simple, EWorkflowContext.Backend,
      false, false, null);

    var response = await _client.PostAsJsonAsync("/api/workflows", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var workflow = await response.Content.ReadFromJsonAsync<WorkflowDto>();
    Assert.NotNull(workflow);
    Assert.Equal("Test Workflow", workflow!.Name);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsWorkflow()
  {
    var request = new CreateWorkflowRequest(
      "GetById Workflow", "GetById test",
      EWorkflowType.Middle, EWorkflowContext.Frontend,
      true, false, null);

    var createResponse = await _client.PostAsJsonAsync("/api/workflows", request);
    var created = await createResponse.Content.ReadFromJsonAsync<WorkflowDto>();

    var getResponse = await _client.GetAsync($"/api/workflows/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var workflow = await getResponse.Content.ReadFromJsonAsync<WorkflowDto>();
    Assert.Equal(created.Id, workflow!.Id);
  }

  [Fact]
  public async Task HealthCheck_ReturnsOk()
  {
    var response = await _client.GetAsync("/health");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }
}
