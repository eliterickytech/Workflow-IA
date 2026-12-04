using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

internal static class JiraDevelopmentCompletion
{
  internal sealed record Delivery(JsonObject Issue, JiraDevelopmentEvidence Evidence, string? AssociatedParent);

  internal static IReadOnlyList<Delivery> Select(IEnumerable<JsonObject> candidates,
    IReadOnlyDictionary<string, JsonObject> parents, JsonObject me, JiraSprintQuery query)
  {
    var selected = new Dictionary<string, Delivery>(StringComparer.OrdinalIgnoreCase);
    foreach (var issue in candidates)
    {
      var parentKey = issue["fields"]?["parent"]?["key"]?.GetValue<string>();
      var parent = parentKey is null ? null : parents.GetValueOrDefault(parentKey);
      var evidence = Find(issue, me, query, parent);
      if (evidence is null) continue;
      var type = Normalize(issue["fields"]?["issuetype"]?["name"]?.GetValue<string>());
      var target = type.StartsWith("codificacao") ? parent! : issue;
      var key = target["key"]!.GetValue<string>();
      if (!selected.TryGetValue(key, out var prior) || prior.Evidence.CompletedAt < evidence.CompletedAt)
        selected[key] = new Delivery(target, evidence, type.StartsWith("associado") ? parentKey : null);
    }
    foreach (var parent in selected.Values.Select(d => d.AssociatedParent).OfType<string>().ToList()) selected.Remove(parent);
    return selected.Values.ToList();
  }

  internal static string Normalize(string? value) => string.Concat((value ?? "").Normalize(NormalizationForm.FormD)
    .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

  internal static bool IsUser(JsonNode? user, JsonObject me) => new[] { "accountId", "key", "name" }
    .Any(k => user?[k]?.GetValue<string>() is { Length: > 0 } id &&
      string.Equals(id, me[k]?.GetValue<string>(), StringComparison.OrdinalIgnoreCase));

  internal static bool IsUserId(string? id, JsonObject me) => !string.IsNullOrEmpty(id) &&
    new[] { "accountId", "key", "name" }.Any(k => string.Equals(id, me[k]?.GetValue<string>(), StringComparison.OrdinalIgnoreCase));

  internal static JiraDevelopmentEvidence? Find(JsonObject issue, JsonObject me, JiraSprintQuery query, JsonObject? parent)
  {
    var fields = issue["fields"]!;
    var type = Normalize(fields["issuetype"]?["name"]?.GetValue<string>());
    var coding = type.StartsWith("codificacao");
    var maintenance = type == "manutencao";
    var standalone = type is "apoio" or "spike";
    var dataload = type.StartsWith("associado") &&
      (Normalize(fields["summary"]?.GetValue<string>()).Contains("dataload") ||
       Normalize(parent?["fields"]?["summary"]?.GetValue<string>()).Contains("dataload"));
    if (!coding && !maintenance && !dataload && !standalone) return null;
    if (coding && Normalize(parent?["fields"]?["issuetype"]?["name"]?.GetValue<string>()) != "story") return null;
    var currentStatus = Normalize(fields["status"]?["name"]?.GetValue<string>());
    if ((coding || dataload || standalone) && currentStatus is not ("closed" or "concluido" or "done" or "fechado")) return null;

    var histories = issue["changelog"]?["histories"]?.AsArray().OfType<JsonObject>()
      .OrderBy(h => DateTimeOffset.Parse(h["created"]!.GetValue<string>(), CultureInfo.InvariantCulture)).ToList() ?? [];
    var worklogs = fields["worklog"]?["worklogs"]?.AsArray().OfType<JsonObject>().ToList() ?? [];
    var assigneeIsMe = IsUser(fields["assignee"], me);
    var hasDevelopmentTransition = !coding && !standalone && histories.Any(h => h["items"]!.AsArray().OfType<JsonObject>()
      .Any(c => c["field"]?.GetValue<string>() == "status" && Normalize(c["toString"]?.GetValue<string>()) == "desenvolvimento concluido"));

    foreach (var history in histories.AsEnumerable().Reverse())
    {
      var changes = history["items"]!.AsArray().OfType<JsonObject>().ToList();
      var assignment = changes.FirstOrDefault(c => c["field"]?.GetValue<string>() == "assignee");
      var responsible = assignment is null ? assigneeIsMe : IsUserId(assignment["to"]?.GetValue<string>(), me);
      var moment = DateTimeOffset.Parse(history["created"]!.GetValue<string>(), CultureInfo.InvariantCulture);
      var transition = changes.FirstOrDefault(c => c["field"]?.GetValue<string>() == "status");
      var status = Normalize(transition?["toString"]?.GetValue<string>());
      var closed = status is "closed" or "concluido" or "done" or "fechado";
      var completed = hasDevelopmentTransition ? status == "desenvolvimento concluido" : closed;
      var personalHours = worklogs.Any(w => IsUser(w["author"], me) &&
        (w["timeSpentSeconds"]?.GetValue<long>() ?? 0) > 0 &&
        DateTimeOffset.TryParse(w["started"]?.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var started) && started <= moment);
      var ownerMatches = standalone ? IsUser(history["author"], me)
        : dataload ? personalHours || IsUser(history["author"], me)
        : IsUser(history["author"], me) || responsible && (coding || personalHours);
      var date = DateOnly.FromDateTime(moment.Date);
      if (completed && ownerMatches && (query.StartDate is null || date >= query.StartDate) &&
          (query.EndDate is null || date <= query.EndDate))
        return new JiraDevelopmentEvidence(issue["key"]!.GetValue<string>(), moment,
          standalone ? (type == "apoio" ? "Apoio concluido por voce" : "Spike concluida por voce")
            : coding ? "Codificacao encerrada" : maintenance ? "Desenvolvimento concluido na propria manutencao"
            : personalHours ? "Dataload associado: horas proprias e fechamento" : "Dataload associado: conclusao registrada por voce");
      if (standalone && closed) return null;
      if (assignment is not null) assigneeIsMe = IsUserId(assignment["from"]?.GetValue<string>(), me);
    }
    return null;
  }
}
