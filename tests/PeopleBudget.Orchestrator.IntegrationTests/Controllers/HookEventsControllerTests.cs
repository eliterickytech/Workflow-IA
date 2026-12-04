using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Shared.Hooks;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao full-stack do HookEventsController (RIC-51 / HOOKS-2):
/// registro global (sessao livre) e painel agregado de efetividade. Exercita o
/// caminho completo API -> MediatR -> aggregate -> colecao hook_events (Mongo2Go).
/// </summary>
[Collection("Integration")]
public class HookEventsControllerTests
{
  private readonly HttpClient _client;

  public HookEventsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task Record_Valid_ReturnsAccepted()
  {
    var request = new RecordHookEventGlobalRequest("ascii_markdown_guard", "warn", "diacriticos");

    var response = await _client.PostAsJsonAsync("/api/hook-events", request);

    Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
  }

  [Fact]
  public async Task Record_BlankHookName_ReturnsBadRequest()
  {
    var request = new RecordHookEventGlobalRequest(" ", "ok");

    var response = await _client.PostAsJsonAsync("/api/hook-events", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Record_BlankStatus_ReturnsBadRequest()
  {
    var request = new RecordHookEventGlobalRequest("secret_scan", "");

    var response = await _client.PostAsJsonAsync("/api/hook-events", request);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Stats_ReturnsOkAndResponse()
  {
    var response = await _client.GetAsync("/api/hook-events/stats?days=30");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var stats = await response.Content.ReadFromJsonAsync<HookStatsResponse>();
    Assert.NotNull(stats);
    Assert.Equal(30, stats!.Days);
    Assert.NotNull(stats.Hooks);
  }

  [Fact]
  public async Task Record_ThenStats_ReflectsEvent()
  {
    // Ponta-a-ponta: registra um evento com nome unico e confirma que ele aparece
    // agregado nas stats (POST -> colecao -> GET stats). Cobre CA-1 + CA-3 no nivel API.
    var hookName = "e2e_probe_" + Guid.NewGuid().ToString("N")[..8];

    var post = await _client.PostAsJsonAsync("/api/hook-events",
      new RecordHookEventGlobalRequest(hookName, "block", "boom"));
    Assert.Equal(HttpStatusCode.Accepted, post.StatusCode);

    var response = await _client.GetAsync("/api/hook-events/stats?days=1");
    var stats = await response.Content.ReadFromJsonAsync<HookStatsResponse>();

    var probe = stats!.Hooks.SingleOrDefault(h => h.HookName == hookName);
    Assert.NotNull(probe);
    Assert.Equal(1, probe!.Fires);
    Assert.Equal(1, probe.Blocks);
  }
}
