using System.Globalization;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

internal static class JiraReworkVerification
{
  internal static readonly string[] QaFields = ["customfield_11025", "customfield_10037", "customfield_25307"];

  internal static IEnumerable<string> LinkedBugKeys(JsonObject origin) =>
    (origin["fields"]?["subtasks"] as JsonArray ?? []).OfType<JsonObject>()
      .Where(child => IsBugType(child["fields"]?["issuetype"]?["name"]?.GetValue<string>()))
      .Select(child => child["key"]!.GetValue<string>())
      .Concat((origin["fields"]?["issuelinks"] as JsonArray ?? []).OfType<JsonObject>()
        .Where(link => JiraDevelopmentCompletion.Normalize(link["type"]?["name"]?.GetValue<string>()) is "associado" or "causado por")
        .Select(link => (link["outwardIssue"] ??
          (JiraDevelopmentCompletion.Normalize(link["type"]?["name"]?.GetValue<string>()) == "associado" ? link["inwardIssue"] : null))?["key"]?.GetValue<string>())
        .OfType<string>());

  internal static bool IsBugType(string? type) => JiraDevelopmentCompletion.Normalize(type) is
    "manutencao" or "defeito (sub-tarefa)" or "bug";

  internal static JiraReworkEvidence? Verify(JsonObject origin, JsonObject source,
    JiraDevelopmentEvidence development, JsonObject maintenance, JiraBoardIssue parsed, JsonObject me)
  {
    if (!IsBugType(parsed.IssueType)) return null;
    if (!LinkedBugKeys(origin).Concat(LinkedBugKeys(source))
          .Contains(parsed.Key, StringComparer.OrdinalIgnoreCase)) return null;
    var fields = maintenance["fields"];
    var testers = QaFields.SelectMany(field => new[] { origin["fields"]?[field], source["fields"]?[field] }).ToList();
    bool IsQa(JsonObject actor) => !JiraDevelopmentCompletion.IsUser(actor, me)
      && testers.Any(tester => JiraDevelopmentCompletion.IsUser(tester, actor));
    var events = new List<(JsonObject Actor, DateTimeOffset At)>();
    if (fields?["creator"] is JsonObject creator && IsQa(creator) &&
        DateTimeOffset.TryParse(fields["created"]?.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var created))
      events.Add((creator, created));
    foreach (var history in (maintenance["changelog"]?["histories"] as JsonArray ?? []).OfType<JsonObject>())
    {
      if (history["author"] is not JsonObject author || !IsQa(author)) continue;
      var reportsDefect = (history["items"] as JsonArray ?? []).OfType<JsonObject>().Any(change =>
        change["field"]?.GetValue<string>() == "status" &&
        JiraDevelopmentCompletion.Normalize(change["toString"]?.GetValue<string>()) == "em analise do defeito");
      if (reportsDefect && DateTimeOffset.TryParse(history["created"]?.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
        events.Add((author, at));
    }
    var report = events.Where(e => e.At >= development.CompletedAt).OrderBy(e => e.At).FirstOrDefault();
    if (report.Actor is null) return null;
    var parentKey = fields?["parent"]?["key"]?.GetValue<string>();
    var linkType = parentKey == origin["key"]?.GetValue<string>() || parentKey == source["key"]?.GetValue<string>()
      ? "Subtarefa" : new[] { origin, source }
        .SelectMany(i => (i["fields"]?["issuelinks"] as JsonArray ?? []).OfType<JsonObject>())
        .First(link => (link["outwardIssue"] ?? link["inwardIssue"])?["key"]?.GetValue<string>() == parsed.Key
          && JiraDevelopmentCompletion.Normalize(link["type"]?["name"]?.GetValue<string>()) is "associado" or "causado por")
        ["type"]!["name"]!.GetValue<string>();
    return new JiraReworkEvidence(parsed, origin["key"]!.GetValue<string>(), linkType,
      report.Actor["displayName"]?.GetValue<string>() ?? report.Actor["name"]?.GetValue<string>() ?? "QA", report.At);
  }
}
