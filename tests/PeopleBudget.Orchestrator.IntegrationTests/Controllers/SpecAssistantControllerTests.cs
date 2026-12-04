using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.API.Controllers.Execution;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>Cobre o SpecAssistantController (RIC-99, frente 1: leitura/escrita de
/// refinamento passou por queries/command MediatR, sem repositorio no controller).
/// Nao exercita o endpoint /turn (depende de LLM/RAG externo).</summary>
[Collection("Integration")]
public class SpecAssistantControllerTests
{
  private readonly HttpClient _client;

  public SpecAssistantControllerTests(CustomWebApplicationFactory factory) => _client = factory.CreateClient();

  [Fact]
  public async Task List_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/spec-assistant/refinements");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var list = await response.Content.ReadFromJsonAsync<List<SpecRefinementDto>>();
    Assert.NotNull(list);
  }

  [Fact]
  public async Task Save_ThenGetById_RoundTrips()
  {
    var request = new SaveSpecRefinementRequest(
      null, "RIC-123", (int)ESpecRefinementMode.Business,
      new List<SpecMessageDto> { new("po", "requisito", DateTime.UtcNow) },
      "artefato", 70, false, null);

    var createResponse = await _client.PostAsJsonAsync("/api/spec-assistant/refinements", request);
    Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
    var created = await createResponse.Content.ReadFromJsonAsync<SpecRefinementDto>();
    Assert.NotNull(created);
    Assert.Equal("RIC-123", created!.IssueKey);

    var getResponse = await _client.GetAsync($"/api/spec-assistant/refinements/{created.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var fetched = await getResponse.Content.ReadFromJsonAsync<SpecRefinementDto>();
    Assert.Equal(created.Id, fetched!.Id);
    Assert.Equal(70, fetched.Certainty);
  }
}
