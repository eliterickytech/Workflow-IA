using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Jira;

/// <summary>
/// Jira pela API do orquestrador (<c>GET /api/jira/issue/{key}</c>), autenticado com o token do
/// harness. Quem fala com o Jira e o orquestrador, com o host e o PAT do usuario guardados no
/// banco: este processo nao le credencial de lugar nenhum, nem do ambiente.
/// Null em qualquer falha — o hook cai no fallback local.
/// </summary>
public sealed class JiraGateway(PeopleBudgetHomeState state) : IJiraGateway
{
  public bool HasCredentials => state.LoadBearer() is not null;

  public JiraIssueSnapshot? GetIssue(string issueKey)
  {
    if (state.LoadBearer() is not { } token) return null;

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/jira/issue/{Uri.EscapeDataString(issueKey)}";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode) return null;

      var raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      return Parse(raw);
    }
    catch (Exception)
    {
      return null;
    }
  }

  public TrackerCommentsQuery GetComments(string issueKey)
  {
    if (state.LoadBearer() is not { } token) return TrackerCommentsQuery.Unverified("sem sessao do Portal (refaca o login)");

    try
    {
      using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
      http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
      var url = $"{HookEnvironment.ApiBaseUrl()}/api/jira/issue/{Uri.EscapeDataString(issueKey)}";
      using var resp = http.GetAsync(url).GetAwaiter().GetResult();
      if (!resp.IsSuccessStatusCode)
        return TrackerCommentsQuery.Unverified($"API respondeu {(int)resp.StatusCode} ao ler a {issueKey}");

      return ParseComments(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
    }
    catch (Exception ex)
    {
      return TrackerCommentsQuery.Unverified($"API indisponivel: {ex.Message}");
    }
  }

  /// <summary>Comentarios do <c>JiraIssueDto</c> com id, autor, criacao, edicao e texto.</summary>
  /// <param name="raw">Corpo JSON.</param>
  public static TrackerCommentsQuery ParseComments(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw) || JsonNode.Parse(raw) is not JsonObject json)
      return TrackerCommentsQuery.Unverified("resposta vazia da API");

    var comments = new List<TrackerComment>();
    foreach (var c in (json["comments"] as JsonArray ?? []).OfType<JsonObject>())
      comments.Add(new TrackerComment(Str(c["id"]) ?? string.Empty, Str(c["author"]),
        JiraDate(Str(c["created"])), JiraDate(Str(c["updated"])), Str(c["body"]) ?? string.Empty));
    return new TrackerCommentsQuery(true, comments, null);
  }

  /// <summary>Data do Jira (<c>2026-10-27T12:00:00.000+0000</c>): o offset vem sem dois-pontos.</summary>
  /// <param name="value">Texto da data.</param>
  public static DateTimeOffset? JiraDate(string? value)
  {
    if (string.IsNullOrWhiteSpace(value)) return null;
    var normalized = System.Text.RegularExpressions.Regex.Replace(value.Trim(), @"([+-]\d{2})(\d{2})$", "$1:$2");
    return DateTimeOffset.TryParse(normalized, System.Globalization.CultureInfo.InvariantCulture,
      System.Globalization.DateTimeStyles.AssumeUniversal, out var at) ? at : null;
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

  /// <summary>Le o <c>JiraIssueDto</c> da API (camelCase): descricao e comentarios.</summary>
  internal static JiraIssueSnapshot? Parse(string raw)
  {
    if (JsonNode.Parse(raw) is not JsonObject json) return null;

    var description = (json["description"] as JsonValue)?.GetValue<string?>();
    var comments = new List<(string Author, string Body)>();
    if (json["comments"] is JsonArray arr)
    {
      foreach (var c in arr.OfType<JsonObject>())
      {
        var body = (c["body"] as JsonValue)?.GetValue<string?>() ?? string.Empty;
        var author = (c["author"] as JsonValue)?.GetValue<string?>() ?? "?";
        comments.Add((author, body));
      }
    }

    return new JiraIssueSnapshot(description, comments);
  }
}
