using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao full-stack do ActivitiesController.
///
/// Contexto de auth: TestAuthHandler NAO emite claim NameIdentifier/sub. Assim,
/// endpoints que exigem o Guid do usuario (Create, UpdateSubProjects) devolvem
/// 401 — nao ha como criar uma Activity valida por esta via, entao os cenarios
/// happy-path de escrita nao sao alcancaveis e ficam documentados.
///
/// Execute dispara IWorkflowExecutor (MAF/LLM externo) apenas quando a Activity
/// existe; para uma Activity inexistente o handler lanca DomainException antes de
/// tocar o executor, mapeada pelo GlobalExceptionHandler para 422.
/// </summary>
[Collection("Integration")]
public class ActivitiesControllerTests
{
  private readonly HttpClient _client;

  public ActivitiesControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  // ---------------------------------------------------------------------------
  // Consulta
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task List_ReturnsOkAndPagedResult()
  {
    var response = await _client.GetAsync("/api/activities");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var paged = await response.Content.ReadFromJsonAsync<PagedResult<ActivityDto>>();
    Assert.NotNull(paged);
    Assert.NotNull(paged!.Items);
  }

  [Fact]
  public async Task List_WithFilters_ReturnsOk()
  {
    var response = await _client.GetAsync(
      "/api/activities?status=Pending&search=abc&page=1&pageSize=10");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var paged = await response.Content.ReadFromJsonAsync<PagedResult<ActivityDto>>();
    Assert.NotNull(paged);
    Assert.Equal(10, paged!.PageSize);
  }

  [Fact]
  public async Task Summary_ReturnsOkAndCounts()
  {
    var response = await _client.GetAsync("/api/activities/summary");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var summary = await response.Content.ReadFromJsonAsync<ActivitiesSummaryDto>();
    Assert.NotNull(summary);
    // O banco (Mongo2Go) e um fixture de collection compartilhado; nao afirmamos
    // valor absoluto (outras classes de teste podem semear dados), apenas que as
    // contagens sao coerentes (nao-negativas).
    Assert.True(summary!.Total >= 0);
  }

  [Fact]
  public async Task GetById_NonExistent_ReturnsNotFound()
  {
    var response = await _client.GetAsync($"/api/activities/{Guid.NewGuid()}");

    // GetActivityByIdQuery lanca DomainException, capturada pelo controller -> 404.
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task GetById_InvalidId_ReturnsNotFound()
  {
    // Guid invalido tambem vira DomainException("ActivityId invalido"),
    // capturada pelo controller -> 404.
    var response = await _client.GetAsync("/api/activities/not-a-guid");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task ListGates_InvalidId_ReturnsBadRequest()
  {
    var response = await _client.GetAsync("/api/activities/not-a-guid/gates");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task ListGates_ValidId_ReturnsOkAndEmptyList()
  {
    var response = await _client.GetAsync($"/api/activities/{Guid.NewGuid()}/gates");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var gates = await response.Content.ReadFromJsonAsync<List<ExecutionGateDto>>();
    Assert.NotNull(gates);
    Assert.Empty(gates!);
  }

  // ---------------------------------------------------------------------------
  // Escrita gated por identidade do usuario (sem claim -> 401)
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task Create_WithoutUserIdClaim_ReturnsUnauthorized()
  {
    // ACHADO/EXTERNO: sem claim NameIdentifier no token de teste, o controller
    // responde 401 antes de enviar o CreateActivityCommand.
    var request = new CreateActivityRequest(
      "DRHTEST-1", "Titulo", "Descricao", "sprint20",
      Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), 3m);

    var response = await _client.PostAsJsonAsync("/api/activities", request);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task UpdateSubProjects_WithoutUserIdClaim_ReturnsUnauthorized()
  {
    // ACHADO/EXTERNO: idem Create — exige Guid de usuario no token -> 401.
    var request = new UpdateActivitySubProjectsRequest(
      new List<string> { Guid.NewGuid().ToString() });

    var response = await _client.PutAsJsonAsync(
      $"/api/activities/{Guid.NewGuid()}/sub-projects", request);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // Execute
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task Execute_NonExistentActivity_ReturnsUnprocessableEntity()
  {
    // Activity inexistente: o handler lanca DomainException("nao encontrada")
    // ANTES de tocar o IWorkflowExecutor. O controller nao captura, entao o
    // GlobalExceptionHandler mapeia DomainException generica para 422.
    var request = new ExecuteActivityRequest();

    var response = await _client.PostAsJsonAsync(
      $"/api/activities/{Guid.NewGuid()}/execute", request);

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }

  // ---------------------------------------------------------------------------
  // Launch (removido): atividade executa pelo MAF, nunca numa CLI aberta por fora
  // ---------------------------------------------------------------------------

  /// <summary>O /launch abria uma CLI local que conduzia a atividade fora do MAF, sem o
  /// controle nem o rastro da execucao. Saiu na RIC-282 e nao pode voltar sem ninguem ver.</summary>
  [Fact]
  public async Task Launch_NaoExisteMais()
  {
    var response = await _client.PostAsJsonAsync(
      $"/api/activities/{Guid.NewGuid()}/launch", new { llmProviderId = Guid.NewGuid().ToString() });

    Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
  }

  // ---------------------------------------------------------------------------
  // Delete
  // ---------------------------------------------------------------------------

  [Fact]
  public async Task Delete_InvalidId_ReturnsBadRequest()
  {
    // Guid invalido -> DeleteActivityCommand lanca DomainException,
    // capturada pelo controller -> 400.
    var response = await _client.DeleteAsync("/api/activities/not-a-guid");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Delete_NonExistent_ReturnsNotFound()
  {
    // Guid valido inexistente -> DeleteAsync retorna false -> 404.
    var response = await _client.DeleteAsync($"/api/activities/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }
}
