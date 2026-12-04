using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

internal static class JiraAssignedIssueSelector
{
  internal sealed record Assignment(JsonObject Issue);

  internal static IReadOnlyList<Assignment> Select(IEnumerable<JsonObject> candidates,
    IReadOnlyDictionary<string, JsonObject> parents, JsonObject me)
  {
    var selected = new Dictionary<string, Assignment>(StringComparer.OrdinalIgnoreCase);
    foreach (var candidate in candidates)
    {
      if (!WasAssignedToUser(candidate, me)) continue;
      var fields = candidate["fields"]!;
      var type = JiraDevelopmentCompletion.Normalize(fields["issuetype"]?["name"]?.GetValue<string>());
      var parentKey = fields["parent"]?["key"]?.GetValue<string>();
      var target = type.StartsWith("codificacao") && parentKey is not null
        ? parents.GetValueOrDefault(parentKey) ?? candidate : candidate;
      var key = target["key"]!.GetValue<string>();
      selected.TryAdd(key, new Assignment(target));
    }
    return selected.Values.ToList();
  }

  /// <summary>Atribuida ao usuario agora ou em algum momento do historico (changelog), qualquer
  /// que seja o tipo ou o status: a issue que passou pelo dev e voltou para o QA segue sendo dele.</summary>
  private static bool WasAssignedToUser(JsonObject issue, JsonObject me)
  {
    if (JiraDevelopmentCompletion.IsUser(issue["fields"]?["assignee"], me))
      return true;

    return (issue["changelog"]?["histories"] as JsonArray ?? [])
      .OfType<JsonObject>()
      .SelectMany(history => (history["items"] as JsonArray ?? []).OfType<JsonObject>())
      .Where(item => string.Equals(item["field"]?.GetValue<string>(), "assignee", StringComparison.OrdinalIgnoreCase))
      .Any(item => JiraDevelopmentCompletion.IsUserId(item["to"]?.GetValue<string>(), me));
  }
}
