using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Busca de ISSUE no Jira com o tracker do usuario (auth via
/// JiraUserClientFactory). Retorna null em qualquer falha (o Spec Assistant
/// degrada com aviso amigavel).
/// </summary>
public sealed partial class JiraIssueReader : IJiraIssueReader
{
  private const string SprintField = "customfield_10005";

  private readonly JiraUserClientFactory _factory;
  private readonly ILogger<JiraIssueReader> _logger;

  public JiraIssueReader(JiraUserClientFactory factory, ILogger<JiraIssueReader> logger)
  {
    _factory = factory;
    _logger = logger;
  }

  public async Task<JiraIssueContext?> GetIssueAsync(string userId, string issueKey, CancellationToken ct = default)
  {
    try
    {
      using var client = await _factory.CreateAsync(userId, issueKey, ct);
      if (client is null) return null;

      var url = $"{client.Host}/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}?fields=summary,description,comment,issuetype,status";
      using var resp = await client.Http.GetAsync(url, ct);
      if (!resp.IsSuccessStatusCode)
      {
        _logger.LogWarning("JiraIssueReader: {Key} -> HTTP {Status}.", issueKey, (int)resp.StatusCode);
        return null;
      }

      var raw = await resp.Content.ReadAsStringAsync(ct);
      if (JsonNode.Parse(raw) is not JsonObject json) return null;
      var fields = json["fields"] as JsonObject;

      var comments = new List<JiraCommentItem>();
      if (fields?["comment"]?["comments"] is JsonArray arr)
      {
        foreach (var c in arr.OfType<JsonObject>())
        {
          comments.Add(new JiraCommentItem(
            c["author"]?["displayName"]?.GetValue<string>() ?? "?",
            c["body"]?.GetValue<string>() ?? string.Empty,
            DateTime.TryParse(c["created"]?.GetValue<string>(), out var dt) ? dt : null,
            c["id"] is JsonValue id && id.TryGetValue<string>(out var commentId) ? commentId : null));
        }
      }

      return new JiraIssueContext(
        json["key"]?.GetValue<string>() ?? issueKey,
        fields?["summary"]?.GetValue<string>() ?? "(sem titulo)",
        fields?["issuetype"]?["name"]?.GetValue<string>(),
        fields?["status"]?["name"]?.GetValue<string>(),
        fields?["description"]?.GetValue<string>(),
        comments);
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraIssueReader: erro ao buscar {Key}.", issueKey);
      return null;
    }
  }

  [GeneratedRegex(@"id=(\d+)")]
  private static partial Regex SprintIdRegex();

  [GeneratedRegex(@"state=(\w+)")]
  private static partial Regex SprintStateRegex();

  [GeneratedRegex(@"name=([^,\]]+)")]
  private static partial Regex SprintNameRegex();

  public async Task<IReadOnlyDictionary<string, JiraIssueSprint>> GetSprintsAsync(
    string userId, IReadOnlyCollection<string> issueKeys, CancellationToken ct = default)
  {
    var result = new Dictionary<string, JiraIssueSprint>(StringComparer.OrdinalIgnoreCase);
    if (issueKeys.Count == 0) return result;

    try
    {
      using var client = await _factory.CreateAsync(userId, issueKeys.First(), ct);
      if (client is null) return result;

      var payload = new JsonObject
      {
        ["jql"] = $"key in ({string.Join(",", issueKeys)})",
        ["fields"] = new JsonArray(SprintField),
        ["maxResults"] = issueKeys.Count,
        ["validateQuery"] = false,
      };
      using var resp = await client.Http.PostAsync(
        $"{client.Host}/rest/api/2/search",
        new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"), ct);
      if (!resp.IsSuccessStatusCode)
      {
        _logger.LogWarning("JiraIssueReader: busca de sprints -> HTTP {Status}.", (int)resp.StatusCode);
        return result;
      }

      var raw = await resp.Content.ReadAsStringAsync(ct);
      if (JsonNode.Parse(raw) is not JsonObject json || json["issues"] is not JsonArray issues)
        return result;

      foreach (var issue in issues.OfType<JsonObject>())
      {
        var key = issue["key"]?.GetValue<string>();
        if (key is null) continue;
        var sprint = ParseSprint(key, issue["fields"]?[SprintField]);
        if (sprint is not null) result[key] = sprint;
      }
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraIssueReader: erro ao buscar sprints.");
    }

    return result;
  }

  /// <summary>Greenhopper serializa o sprint como toString
  /// ("...Sprint@1a2b[id=920,state=ACTIVE,name=Sprint 14,...]"); versoes mais
  /// novas do DC devolvem objeto JSON. A ULTIMA entrada do array e a corrente.</summary>
  private static JiraIssueSprint? ParseSprint(string key, JsonNode? field)
  {
    if (field is not JsonArray arr || arr.Count == 0) return null;
    var last = arr[^1];

    if (last is JsonObject obj)
    {
      return new JiraIssueSprint(
        key,
        obj["id"]?.GetValue<long>(),
        obj["name"]?.GetValue<string>(),
        obj["state"]?.GetValue<string>()?.ToUpperInvariant());
    }

    var s = last?.GetValue<string>();
    if (string.IsNullOrEmpty(s)) return null;

    var id = SprintIdRegex().Match(s) is { Success: true } mi && long.TryParse(mi.Groups[1].Value, out var v) ? v : (long?)null;
    var state = SprintStateRegex().Match(s) is { Success: true } ms ? ms.Groups[1].Value.ToUpperInvariant() : null;
    var name = SprintNameRegex().Match(s) is { Success: true } mn ? mn.Groups[1].Value.Trim() : null;
    return new JiraIssueSprint(key, id, name, state);
  }
}
