using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// <see cref="IExecutionChecklistGateway"/> sobre <c>GET /api/executions/{id}/checklist</c> e
/// <c>POST /api/executions/{id}/checklist/system</c>, com o bearer da sessao do Portal (o mesmo dos
/// demais hooks).
/// </summary>
public sealed class OrchestratorChecklistClient(PeopleBudgetHomeState state) : IExecutionChecklistGateway
{
  public ChecklistQuery Get(string executionId)
  {
    var token = state.LoadBearer();
    if (token is null) return ChecklistQuery.Unverified("sem sessao do Portal (refaca o login)");

    try
    {
      using var http = Client(token);
      using var resp = http.GetAsync(Url(executionId)).GetAwaiter().GetResult();
      if (resp.StatusCode == HttpStatusCode.NoContent) return new ChecklistQuery(true, false, [], null);
      if (!resp.IsSuccessStatusCode) return ChecklistQuery.Unverified($"API respondeu {(int)resp.StatusCode}");
      return Parse(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
    }
    catch (Exception ex)
    {
      return ChecklistQuery.Unverified($"API indisponivel: {ex.Message}");
    }
  }

  public bool MarkSystem(string executionId, string kind, string evidence)
  {
    var token = state.LoadBearer();
    if (token is null) return false;

    try
    {
      using var http = Client(token);
      var body = new JsonObject { ["kind"] = kind, ["evidence"] = evidence }.ToJsonString();
      using var content = new StringContent(body, Encoding.UTF8, "application/json");
      using var resp = http.PostAsync(Url(executionId) + "/system", content).GetAwaiter().GetResult();
      return resp.IsSuccessStatusCode;
    }
    catch (Exception)
    {
      return false;
    }
  }

  /// <summary>Le a resposta da API.</summary>
  /// <param name="raw">Corpo JSON.</param>
  public static ChecklistQuery Parse(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw)) return new ChecklistQuery(true, false, [], null);
    if (JsonNode.Parse(raw) is not JsonObject json) return ChecklistQuery.Unverified("resposta invalida da API");

    var items = new List<ChecklistItemView>();
    foreach (var node in json["items"] as JsonArray ?? [])
    {
      if (node is not JsonObject item) continue;
      items.Add(new ChecklistItemView(Str(item["id"]) ?? string.Empty, Str(item["kind"]) ?? string.Empty,
        Bool(item["isFixed"]), Str(item["title"]) ?? string.Empty, Bool(item["checked"])));
    }
    return new ChecklistQuery(true, true, items, null);
  }

  private static HttpClient Client(string token)
  {
    var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    return http;
  }

  private static string Url(string executionId)
    => $"{HookEnvironment.ApiBaseUrl()}/api/executions/{Uri.EscapeDataString(executionId)}/checklist";

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

  private static bool Bool(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<bool>(out var b) && b;
}
