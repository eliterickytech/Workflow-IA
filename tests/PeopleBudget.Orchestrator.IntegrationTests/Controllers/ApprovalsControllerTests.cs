using System.Net;
using System.Net.Http.Json;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Integracao full-stack do ApprovalsController (endpoints /internal/approvals/*). Valida o host
/// bootando com o gate registrado (DI de AgentFramework + store Mongo), a persistencia da pendente e
/// o rendezvous do registry singleton ENTRE requests: POST /tool bloqueia; a UI lista a pendente e
/// decide; o /tool retorna a decisao humana.
/// </summary>
[Collection("Integration")]
public class ApprovalsControllerTests
{
  private readonly HttpClient _client;

  public ApprovalsControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  private sealed record DecisionDto(Guid RequestId, string Decision, string? Reason, string DecidedBy);
  private sealed record PendingDto(Guid RequestId, string? ToolName);

  [Fact]
  public async Task ToolApproval_HumanAllows_ReturnsHumanAllowDecision()
  {
    var toolName = $"Bash-{Guid.NewGuid():N}";
    var body = new
    {
      route = "cli",
      cliTool = "claude",
      toolName,
      sessionId = Guid.NewGuid(),
      toolInput = new Dictionary<string, object?> { ["command"] = "git push" }
    };

    var pendingRequest = _client.PostAsJsonAsync("/internal/approvals/tool", body);

    var requestId = await PollForPendingAsync(toolName);
    Assert.NotEqual(Guid.Empty, requestId);

    var decisionResponse = await _client.PostAsJsonAsync(
      $"/internal/approvals/{requestId}/decision",
      new { decision = "allow", reason = "ok" });
    Assert.Equal(HttpStatusCode.OK, decisionResponse.StatusCode);

    var toolResponse = await pendingRequest;
    toolResponse.EnsureSuccessStatusCode();
    var decision = await toolResponse.Content.ReadFromJsonAsync<DecisionDto>();

    Assert.NotNull(decision);
    Assert.Equal(requestId, decision!.RequestId);
    Assert.Equal("allow", decision.Decision);
    Assert.Equal("human", decision.DecidedBy);

    var stillPending = await GetPendingAsync();
    Assert.DoesNotContain(stillPending, item => item.ToolName == toolName);
  }

  [Fact]
  public async Task Decide_UnknownId_ReturnsNotFound()
  {
    var response = await _client.PostAsJsonAsync(
      $"/internal/approvals/{Guid.NewGuid()}/decision",
      new { decision = "allow" });

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  private async Task<Guid> PollForPendingAsync(string toolName)
  {
    for (var attempt = 0; attempt < 200; attempt++)
    {
      var match = (await GetPendingAsync()).FirstOrDefault(item => item.ToolName == toolName);
      if (match is not null)
        return match.RequestId;
      await Task.Delay(25);
    }

    return Guid.Empty;
  }

  private async Task<IReadOnlyList<PendingDto>> GetPendingAsync()
    => await _client.GetFromJsonAsync<List<PendingDto>>("/internal/approvals") ?? new List<PendingDto>();
}
