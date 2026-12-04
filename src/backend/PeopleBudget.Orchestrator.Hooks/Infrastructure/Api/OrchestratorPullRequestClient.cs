using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// <see cref="IPullRequestGateway"/> sobre <c>GET /api/devops/pull-requests?repo=&amp;sourceBranch=</c>,
/// com o bearer da sessao do Portal (o mesmo dos demais hooks). Quem fala com o provedor e a API,
/// com o PAT do usuario guardado no banco.
/// </summary>
public sealed class OrchestratorPullRequestClient(PeopleBudgetHomeState state) : IPullRequestGateway
{
  public PullRequestQuery Find(string repo, string sourceBranch)
  {
    var token = state.LoadBearer();
    if (token is null) return PullRequestQuery.Unverified("sem sessao do Portal (refaca o login)");

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/devops/pull-requests"
        + $"?repo={Uri.EscapeDataString(repo)}&sourceBranch={Uri.EscapeDataString(sourceBranch)}";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode)
        return PullRequestQuery.Unverified($"API respondeu {(int)resp.StatusCode}");

      return Parse(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
    }
    catch (Exception ex)
    {
      return PullRequestQuery.Unverified($"API indisponivel: {ex.Message}");
    }
  }

  /// <summary>Le a resposta da API; status diferente de <c>ok</c> nao e verificacao.</summary>
  /// <param name="raw">Corpo JSON.</param>
  public static PullRequestQuery Parse(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw) || JsonNode.Parse(raw) is not JsonObject json)
      return PullRequestQuery.Unverified("resposta vazia da API");

    var status = Str(json["status"]);
    if (!string.Equals(status, "ok", StringComparison.OrdinalIgnoreCase))
      return PullRequestQuery.Unverified($"{status ?? "?"}: {Str(json["message"]) ?? "sem detalhe"}");

    var list = new List<RemotePullRequest>();
    foreach (var node in json["pullRequests"] as JsonArray ?? [])
    {
      if (node is not JsonObject pr) continue;
      var id = pr["id"] is JsonValue v && v.TryGetValue<int>(out var n) ? n : 0;
      list.Add(new RemotePullRequest(id, (Str(pr["status"]) ?? string.Empty).ToLowerInvariant(),
        Str(pr["sourceBranch"]) ?? string.Empty, Str(pr["targetBranch"]) ?? string.Empty, Str(pr["url"]),
        DateTimeOffset.TryParse(Str(pr["createdAt"]), System.Globalization.CultureInfo.InvariantCulture,
          System.Globalization.DateTimeStyles.AssumeUniversal, out var created) ? created : null));
    }
    return new PullRequestQuery(true, list, null);
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
