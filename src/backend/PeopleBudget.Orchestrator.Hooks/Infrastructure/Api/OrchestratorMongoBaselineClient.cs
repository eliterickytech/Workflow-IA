using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// <see cref="IMongoBaselineGateway"/> sobre <c>GET /api/mongo-reviews/baseline?executionId=&amp;repository=</c>,
/// com o bearer da sessao do Portal e a execucao ativa do estado do harness.
/// </summary>
public sealed class OrchestratorMongoBaselineClient(PeopleBudgetHomeState state) : IMongoBaselineGateway
{
  public MongoBaselineCheck Check(string repo)
  {
    var token = state.LoadBearer();
    if (token is null) return MongoBaselineCheck.Unverified("sem sessao do Portal (refaca o login)");
    var execution = state.ExecutionId;
    if (string.IsNullOrWhiteSpace(execution)) return MongoBaselineCheck.Unverified("sem execucao registrada");

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/mongo-reviews/baseline"
        + $"?executionId={Uri.EscapeDataString(execution)}&repository={Uri.EscapeDataString(repo)}";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode) return MongoBaselineCheck.Unverified($"API respondeu {(int)resp.StatusCode}");
      return Parse(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
    }
    catch (Exception ex)
    {
      return MongoBaselineCheck.Unverified($"API indisponivel: {ex.Message}");
    }
  }

  /// <summary>Le a resposta da API; sem <c>state</c> nao ha verificacao.</summary>
  /// <param name="raw">Corpo JSON.</param>
  public static MongoBaselineCheck Parse(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw) || JsonNode.Parse(raw) is not JsonObject json || Str(json["state"]) is not { } status)
      return MongoBaselineCheck.Unverified("resposta vazia da API");
    var gaps = new List<MongoBaselineGapView>();
    foreach (var node in json["queries"] as JsonArray ?? [])
    {
      if (node is not JsonObject q) continue;
      gaps.Add(new MongoBaselineGapView(Str(q["name"]) ?? "?", Str(q["collection"]) ?? "?",
        Str(q["missing"]) ?? "before", Str(q["scenario"]) ?? Str(q["name"]) ?? "?", Str(q["reason"]) ?? string.Empty));
    }
    return new MongoBaselineCheck(true, status, Str(json["reason"]) ?? string.Empty, gaps);
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
