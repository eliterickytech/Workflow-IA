using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao do HandoffsController (tela "Handoff e Tokens"): o caminho completo
/// API -> MediatR -> repositorios de execucao e workflow (Mongo2Go), com a janela e o limite
/// saneados pela consulta.
/// </summary>
[Collection("Integration")]
public class HandoffsControllerTests
{
  private readonly HttpClient _client;

  public HandoffsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_Default_ReturnsOkWithThirtyDayWindow()
  {
    var response = await _client.GetAsync("/api/handoffs");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<HandoffsDto>();
    Assert.NotNull(body);
    Assert.Equal(30, body!.Days);
    Assert.NotNull(body.Items);
  }

  [Fact]
  public async Task List_WindowAboveMaximum_IsClampedToOneYear()
  {
    var response = await _client.GetAsync("/api/handoffs?days=9999&limit=9999");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<HandoffsDto>();
    Assert.Equal(365, body!.Days);
  }
}
