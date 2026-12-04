using System.Net;
using System.Net.Http.Json;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Tool server interno "workflow_api" (recovery slice). A maioria das operacoes
// (start_tracking/record_step/complete_execution/fail_execution/list_executions) responde
// dentro do escopo do request, sem I/O externo. get_execution/approve_step passam pelo
// Mongo: com um Id inexistente lancam DomainException -> 422 (GlobalExceptionHandler).
[Collection("Integration")]
public class InternalWorkflowToolsControllerTests
{
  private readonly HttpClient _client;

  public InternalWorkflowToolsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  private Task<HttpResponseMessage> InvokeAsync(object request) =>
    _client.PostAsJsonAsync("/api/toolservers/workflow-api/tools/workflow_api", request);

  [Fact]
  public async Task ListTools_ReturnsWorkflowApi()
  {
    var response = await _client.GetAsync("/api/toolservers/workflow-api/tools");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var tools = await response.Content.ReadFromJsonAsync<List<string>>();
    Assert.NotNull(tools);
    Assert.Contains("workflow_api", tools!);
  }

  [Fact]
  public async Task Invoke_MissingOperation_ReturnsBadRequest()
  {
    var response = await InvokeAsync(new { operation = "" });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Invoke_UnsupportedOperation_ReturnsBadRequest()
  {
    var response = await InvokeAsync(new { operation = "teleport" });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Invoke_StartTracking_ReturnsOk()
  {
    var response = await InvokeAsync(new
    {
      operation = "start_tracking",
      sprint = "sprint-99",
      activity = "DRHTESTE-1"
    });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("TrackedInRequestScope", body);
  }

  [Fact]
  public async Task Invoke_RecordStep_ReturnsOk()
  {
    var response = await InvokeAsync(new
    {
      operation = "record_step",
      executionId = Guid.NewGuid().ToString(),
      agentName = "spec-agent",
      stepOrder = 1
    });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("RecordedInRequestScope", body);
  }

  [Fact]
  public async Task Invoke_CompleteExecution_ReturnsOk()
  {
    var response = await InvokeAsync(new
    {
      operation = "complete_execution",
      executionId = Guid.NewGuid().ToString()
    });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("CompletedInRequestScope", body);
  }

  [Fact]
  public async Task Invoke_FailExecution_ReturnsOk()
  {
    var response = await InvokeAsync(new
    {
      operation = "fail_execution",
      executionId = Guid.NewGuid().ToString()
    });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("FailedInRequestScope", body);
  }

  [Fact]
  public async Task Invoke_ListExecutions_ReturnsOk()
  {
    var response = await InvokeAsync(new { operation = "list_executions" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();
    Assert.Contains("recovery slice", body);
  }

  [Fact]
  public async Task Invoke_GetExecution_UnknownId_ReturnsUnprocessableEntity()
  {
    var response = await InvokeAsync(new
    {
      operation = "get_execution",
      executionId = Guid.NewGuid().ToString()
    });

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }

  [Fact]
  public async Task Invoke_ApproveStep_UnknownId_ReturnsUnprocessableEntity()
  {
    var response = await InvokeAsync(new
    {
      operation = "approve_step",
      executionId = Guid.NewGuid().ToString(),
      stepOrder = 1,
      approved = false
    });

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }
}
