using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao full-stack do ExecutionsController.
///
/// Contexto de auth: TestAuthHandler autentica como role "api-user" e NAO emite
/// claim NameIdentifier/sub. Logo:
///  - endpoints que exigem Guid de usuario (DecideGate) devolvem 401;
///  - DomainException generica cai no GlobalExceptionHandler -> 422; as excecoes
///    especificas capturadas pelo controller (ExecutionNotFoundException e
///    DomainException com "not found") devolvem 404.
///
/// O caminho MAF (POST /api/executions sem ActivityId) dispara IWorkflowExecutor
/// (LLM externo) e NAO e exercitado aqui — apenas o caminho tracking-only.
/// </summary>
[Collection("Integration")]
public class ExecutionsControllerTests
{
  private readonly HttpClient _client;

  public ExecutionsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  // ---------------------------------------------------------------------------
  // Listagem
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task List_ReturnsOkAndPagedResult()
  {
    var response = await _client.GetAsync("/api/executions");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var paged = await response.Content.ReadFromJsonAsync<PagedResult<ExecutionSummaryDto>>();
    Assert.NotNull(paged);
    Assert.NotNull(paged!.Items);
  }

  [Fact]
  public async Task List_WithFilters_ReturnsOk()
  {
    var response = await _client.GetAsync(
      "/api/executions?status=Running&workflow=simple&page=1&pageSize=5");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var paged = await response.Content.ReadFromJsonAsync<PagedResult<ExecutionSummaryDto>>();
    Assert.NotNull(paged);
    Assert.Equal(1, paged!.Page);
    Assert.Equal(5, paged.PageSize);
  }

  [Fact]
  public async Task GetById_NonExistent_ReturnsNotFound()
  {
    // Guid bem formado porem inexistente: GetExecutionQuery lanca
    // DomainException("... not found."), capturada pelo controller -> 404.
    var response = await _client.GetAsync($"/api/executions/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // Start (caminho tracking-only)
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task Start_TrackingWithInvalidActivityId_ReturnsBadRequest()
  {
    var request = new StartExecutionRequest(ActivityId: "not-a-guid");

    var response = await _client.PostAsJsonAsync("/api/executions", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Start_TrackingWithNonExistentActivity_ReturnsNotFound()
  {
    var request = new StartExecutionRequest(ActivityId: Guid.NewGuid().ToString());

    var response = await _client.PostAsJsonAsync("/api/executions", request);

    // RegisterExecutionTrackingCommand -> ActivityNotFoundException,
    // capturada pelo controller -> 404.
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // SetProject (PATCH /{id}/project)
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task SetProject_InvalidId_ReturnsBadRequest()
  {
    var request = new SetExecutionProjectRequest("HR-PEOPLEBUDGET");

    var response = await _client.PatchAsJsonAsync("/api/executions/not-a-guid/project", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task SetProject_NonExistent_ReturnsNotFound()
  {
    var request = new SetExecutionProjectRequest("HR-PEOPLEBUDGET");

    var response = await _client.PatchAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/project", request);

    // Load lanca ExecutionNotFoundException antes de resolver o projeto -> 404.
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // Hook events e steps
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task RecordHookEvent_InvalidId_ReturnsBadRequest()
  {
    var request = new RecordHookEventRequest("file_scope_guard", "ok");

    var response = await _client.PostAsJsonAsync(
      "/api/executions/not-a-guid/hook-events", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task RecordHookEvent_NonExistent_ReturnsNotFound()
  {
    var request = new RecordHookEventRequest("file_scope_guard", "ok");

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/hook-events", request);

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  /// <summary>Step nao se registra a mao: o MAF grava cada um na execucao. As rotas que
  /// faziam isso por fora sairam na RIC-282 e nao podem voltar sem ninguem ver.</summary>
  [Theory]
  [InlineData("start")]
  [InlineData("end")]
  [InlineData("retry")]
  public async Task RegistroManualDeStep_NaoExisteMais(string action)
  {
    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/steps/{action}", new { agentId = "architect", stepOrder = 1 });

    Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
  }

  [Fact]
  public async Task SetStepRunSubProject_InvalidExecId_ReturnsBadRequest()
  {
    var request = new SetStepRunSubProjectRequest("Worker-Products");

    var response = await _client.PatchAsJsonAsync(
      $"/api/executions/not-a-guid/steps/{Guid.NewGuid()}/sub-project", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task SetStepRunSubProject_InvalidStepRunId_ReturnsBadRequest()
  {
    var request = new SetStepRunSubProjectRequest("Worker-Products");

    var response = await _client.PatchAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/steps/not-a-guid/sub-project", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task SetStepRunSubProject_NonExistentExecution_ReturnsNotFound()
  {
    var request = new SetStepRunSubProjectRequest("Worker-Products");

    var response = await _client.PatchAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/steps/{Guid.NewGuid()}/sub-project", request);

    // Load lanca DomainException, capturada pelo controller -> 404.
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // Complete / Fail
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task Complete_InvalidId_ReturnsBadRequest()
  {
    var request = new CompleteExecutionRequest();

    var response = await _client.PutAsJsonAsync(
      "/api/executions/not-a-guid/complete", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Complete_NonExistent_ReturnsNotFound()
  {
    var request = new CompleteExecutionRequest(FinalVerdict: "APROVADO");

    var response = await _client.PutAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/complete", request);

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Fail_InvalidId_ReturnsBadRequest()
  {
    var request = new FailExecutionRequest("boom");

    var response = await _client.PutAsJsonAsync(
      "/api/executions/not-a-guid/fail", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Fail_NonExistent_ReturnsNotFound()
  {
    // Reason obrigatorio no handler; passamos valido para chegar ao Load -> 404.
    var request = new FailExecutionRequest("boom");

    var response = await _client.PutAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/fail", request);

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // Gates
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task ListGates_InvalidId_ReturnsBadRequest()
  {
    var response = await _client.GetAsync("/api/executions/not-a-guid/gates");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task ListGates_ValidId_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync($"/api/executions/{Guid.NewGuid()}/gates");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var gates = await response.Content.ReadFromJsonAsync<List<ExecutionGateDto>>();
    Assert.NotNull(gates);
    Assert.Empty(gates!);
  }

  [Fact]
  public async Task RequestGate_InvalidId_ReturnsBadRequest()
  {
    var request = new RequestExecutionGateRequest("review", null);

    var response = await _client.PostAsJsonAsync(
      "/api/executions/not-a-guid/gates", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task RequestGate_EmptyGateName_ReturnsBadRequest()
  {
    var request = new RequestExecutionGateRequest("", null);

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/gates", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task RequestGate_NonExistentExecution_ReturnsNotFound()
  {
    var request = new RequestExecutionGateRequest("review", "detalhe");

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/gates", request);

    // Execucao inexistente -> DomainException, capturada -> 404.
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task GetGate_InvalidGateId_ReturnsBadRequest()
  {
    var response = await _client.GetAsync(
      $"/api/executions/{Guid.NewGuid()}/gates/not-a-guid");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task GetGate_NonExistent_ReturnsNotFound()
  {
    var response = await _client.GetAsync(
      $"/api/executions/{Guid.NewGuid()}/gates/{Guid.NewGuid()}");

    // Query devolve null -> controller responde 404.
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task DecideGate_InvalidGateId_ReturnsBadRequest()
  {
    var request = new DecideExecutionGateRequest("approved", null);

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/gates/not-a-guid/decide", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task DecideGate_EmptyVerdict_ReturnsBadRequest()
  {
    var request = new DecideExecutionGateRequest("", null);

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/gates/{Guid.NewGuid()}/decide", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task DecideGate_WithoutUserIdClaim_ReturnsUnauthorized()
  {
    // ACHADO/EXTERNO: TestAuthHandler nao emite claim NameIdentifier/sub, entao
    // CurrentActor() retorna userId nulo e o controller responde 401 antes de
    // enviar o comando. Decidir gate exige um Guid de usuario valido no token.
    var request = new DecideExecutionGateRequest("approved", "ok");

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/gates/{Guid.NewGuid()}/decide", request);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // ApproveStep
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task ApproveStep_InvalidId_ReturnsBadRequest()
  {
    var request = new ApproveExecutionStepRequest(Approved: true);

    var response = await _client.PostAsJsonAsync(
      "/api/executions/not-a-guid/approve-step", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task ApproveStep_RejectWithoutFeedback_ReturnsBadRequest()
  {
    // Approved=false exige Feedback -> validacao no controller.
    var request = new ApproveExecutionStepRequest(Approved: false, Feedback: null);

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/approve-step", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task ApproveStep_NonExistent_ReturnsConflict()
  {
    // Execucao inexistente -> DomainException, capturada pelo controller como
    // Conflict (409) — o handler nao chega a chamar o executor.
    var request = new ApproveExecutionStepRequest(Approved: true);

    var response = await _client.PostAsJsonAsync(
      $"/api/executions/{Guid.NewGuid()}/approve-step", request);

    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
  }
}
