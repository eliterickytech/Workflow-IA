using System.Net;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

public sealed partial class JiraSprintReader
{
  internal static string BuildDevelopmentJql(JiraSprintQuery query)
  {
    var jql = "assignee WAS currentUser()";
    if (query.StartDate is { } start) jql += $" AND updated >= \"{start:yyyy-MM-dd}\"";
    if (query.EndDate is { } end) jql += $" AND updated < \"{end.AddDays(1):yyyy-MM-dd}\"";
    return jql + " ORDER BY key ASC";
  }

  private async Task<JiraSprintReadResult> GetCompletedDevelopmentAsync(
    JiraUserClientFactory.JiraClient client, JiraSprintQuery query, CancellationToken ct)
  {
    client.Http.Timeout = TimeSpan.FromSeconds(60);
    try
    {
      var me = JsonNode.Parse(await client.Http.GetStringAsync($"{client.Host}/rest/api/2/myself", ct))!.AsObject();
      var developerField = await ResolveDeveloperFieldAsync(client, ct);
      var fields = string.Join(",", BaseFields.Concat(StoryPointsFields()).Concat(["parent", "subtasks", "worklog", "creator"])
        .Concat(JiraReworkVerification.QaFields).Concat(developerField is null ? [] : [developerField]));
      var candidates = await SearchDevelopmentAsync(client, BuildDevelopmentJql(query), fields, false, ct);
      var assignedCandidates = candidates.ToList();
      var parents = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
      var parentKeys = candidates.Select(i => i["fields"]?["parent"]?["key"]?.GetValue<string>())
        .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
      foreach (var batch in parentKeys.Chunk(50))
        foreach (var parent in await SearchDevelopmentAsync(client, $"key in ({string.Join(',', batch)})", fields, false, ct))
          parents[parent["key"]!.GetValue<string>()] = parent;

      var selected = new Dictionary<string, JiraBoardIssue>(StringComparer.OrdinalIgnoreCase);
      var associatedParents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      var completionCandidates = await FetchChangelogAsync(client, candidates.Where(IsDevelopmentEvidenceCandidate).ToList(), fields, ct);
      foreach (var issue in completionCandidates)
      {
        var type = JiraDevelopmentCompletion.Normalize(issue["fields"]?["issuetype"]?["name"]?.GetValue<string>());
        if (type is "manutencao" or "manutencao (sub-tarefa)" || type.StartsWith("associado"))
          await CompleteWorklogsAsync(client, issue, ct);
      }
      foreach (var delivery in JiraDevelopmentCompletion.Select(completionCandidates, parents, me, query))
      {
        var parsed = ParseIssue(delivery.Issue, developerField);
        if (parsed is null) continue;
        selected[parsed.Key] = parsed with { DevelopmentEvidence = delivery.Evidence };
        if (delivery.AssociatedParent is { } parent) associatedParents[parsed.Key] = parent;
      }
      var completionByIssue = selected.Values.Where(i => i.DevelopmentEvidence is not null)
        .ToDictionary(i => i.Key, i => i.DevelopmentEvidence!, StringComparer.OrdinalIgnoreCase);
      var assignments = JiraAssignedIssueSelector.Select(assignedCandidates, parents, me);
      foreach (var delivery in assignments)
      {
        var parsed = ParseIssue(delivery.Issue, developerField);
        if (parsed is null) continue;
        if (completionByIssue.TryGetValue(parsed.Key, out var evidence))
          parsed = parsed with { DevelopmentEvidence = evidence };
        selected[parsed.Key] = parsed;
      }
      if (query.StartDate is null || query.EndDate is null)
      {
        var sprintClause = string.IsNullOrWhiteSpace(query.SprintName) ? "sprint in openSprints()"
          : $"sprint = \"{query.SprintName.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
        var inSprint = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var batch in selected.Keys.Concat(associatedParents.Values).Distinct().Chunk(50))
          foreach (var item in await SearchDevelopmentAsync(client, $"key in ({string.Join(',', batch)}) AND {sprintClause}", "key", false, ct))
            inSprint.Add(item["key"]!.GetValue<string>());
        foreach (var key in selected.Keys.ToArray())
          if (!inSprint.Contains(key) && !(associatedParents.TryGetValue(key, out var parent) && inSprint.Contains(parent)))
            selected.Remove(key);
      }

      var issues = selected.Values.OrderBy(i => i.Key, StringComparer.Ordinal).ToList();
      var rawIssues = candidates.Concat(parents.Values).DistinctBy(i => i["key"]!.GetValue<string>())
        .ToDictionary(i => i["key"]!.GetValue<string>(), StringComparer.OrdinalIgnoreCase);
      var maintenanceKeys = issues.Where(i => i.DevelopmentEvidence is not null).SelectMany(i =>
          JiraReworkVerification.LinkedBugKeys(rawIssues[i.Key])
            .Concat(rawIssues.TryGetValue(i.DevelopmentEvidence!.SourceKey, out var source)
              ? JiraReworkVerification.LinkedBugKeys(source) : []))
        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
      var maintenanceIssues = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
      foreach (var batch in maintenanceKeys.Chunk(50))
        foreach (var maintenance in await SearchDevelopmentAsync(client, $"key in ({string.Join(',', batch)})", fields, true, ct))
        {
          if ((maintenance["changelog"]?["total"]?.GetValue<int>() ?? 0) > (maintenance["changelog"]?["histories"]?.AsArray().Count ?? 0))
            continue;
          maintenanceIssues[maintenance["key"]!.GetValue<string>()] = maintenance;
        }
      var verifiedRework = new List<JiraReworkEvidence>();
      foreach (var original in issues)
      {
        var origin = rawIssues[original.Key];
        if (original.DevelopmentEvidence is null || !rawIssues.TryGetValue(original.DevelopmentEvidence.SourceKey, out var source)) continue;
        foreach (var key in JiraReworkVerification.LinkedBugKeys(origin)
          .Concat(JiraReworkVerification.LinkedBugKeys(source)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
          if (!maintenanceIssues.TryGetValue(key, out var maintenance)) continue;
          var parsed = ParseIssue(maintenance, developerField);
          if (parsed is null) continue;
          var evidence = JiraReworkVerification.Verify(origin, source, original.DevelopmentEvidence, maintenance, parsed, me);
          if (evidence is not null) verifiedRework.Add(evidence);
        }
      }
      var sprint = query.SprintName is null ? null : await ResolveSprintAsync(client, query, ct);
      return JiraSprintReadResult.Ok(new JiraSprintSnapshot(sprint, issues, 0,
        issues.Count(i => !i.HasEstimate), false, client.Host, verifiedRework));
    }
    catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
    {
      return JiraSprintReadResult.Fail(EJiraSprintReadError.Unauthorized, "Jira recusou a credencial do usuario.");
    }
  }

  private static bool IsDevelopmentEvidenceCandidate(JsonObject issue)
  {
    var fields = issue["fields"];
    var type = JiraDevelopmentCompletion.Normalize(fields?["issuetype"]?["name"]?.GetValue<string>());
    var status = JiraDevelopmentCompletion.Normalize(fields?["status"]?["name"]?.GetValue<string>());
    return type is "story" or "historia" or "manutencao" or "manutencao (sub-tarefa)" ||
      type.StartsWith("associado") || status.Contains("desenvolvimento concluido") ||
      status.Contains("concluido") || status is "done" or "closed" or "fechado";
  }

  private static async Task<List<JsonObject>> FetchChangelogAsync(JiraUserClientFactory.JiraClient client,
    IReadOnlyList<JsonObject> candidates, string fields, CancellationToken ct)
  {
    var result = new List<JsonObject>();
    foreach (var batch in candidates.Chunk(50))
    {
      var keys = batch.Select(i => i["key"]!.GetValue<string>());
      result.AddRange(await SearchDevelopmentAsync(client, $"key in ({string.Join(',', keys)})", fields, true, ct));
    }
    return result;
  }

  private static async Task<List<JsonObject>> SearchDevelopmentAsync(JiraUserClientFactory.JiraClient client,
    string jql, string fields, bool history, CancellationToken ct)
  {
    var result = new List<JsonObject>();
    for (var start = 0; ;)
    {
      var url = $"{client.Host}/rest/api/2/search?jql={Uri.EscapeDataString(jql)}&startAt={start}&maxResults=50&fields={Uri.EscapeDataString(fields)}"
        + (history ? "&expand=changelog" : "");
      var body = JsonNode.Parse(await client.Http.GetStringAsync(url, ct))!.AsObject();
      var page = body["issues"]!.AsArray();
      result.AddRange(page.OfType<JsonObject>());
      start += page.Count;
      if (start >= (body["total"]?.GetValue<int>() ?? start)) return result;
      if (page.Count == 0) throw new HttpRequestException("Busca incompleta do Jira.");
    }
  }

  private static async Task CompleteWorklogsAsync(JiraUserClientFactory.JiraClient client, JsonObject issue, CancellationToken ct)
  {
    var worklog = issue["fields"]?["worklog"];
    if ((worklog?["total"]?.GetValue<int>() ?? 0) <= (worklog?["worklogs"]?.AsArray().Count ?? 0)) return;
    var logs = new JsonArray();
    for (var start = 0; ;)
    {
      var body = JsonNode.Parse(await client.Http.GetStringAsync(
        $"{client.Host}/rest/api/2/issue/{Uri.EscapeDataString(issue["key"]!.GetValue<string>())}/worklog?startAt={start}&maxResults=100", ct))!;
      var page = body["worklogs"]!.AsArray();
      foreach (var log in page) logs.Add(log!.DeepClone());
      start += page.Count;
      if (start >= (body["total"]?.GetValue<int>() ?? start)) break;
      if (page.Count == 0) throw new HttpRequestException("Apontamentos incompletos do Jira.");
    }
    issue["fields"]!["worklog"]!["worklogs"] = logs;
  }
}
