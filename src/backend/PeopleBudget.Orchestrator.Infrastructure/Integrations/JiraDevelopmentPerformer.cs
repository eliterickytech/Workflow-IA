using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

internal static class JiraDevelopmentPerformer
{
  internal sealed record Completion(string CollaboratorName, DateTimeOffset CompletedAt);

  internal static string? Resolve(JsonObject issue) => ResolveCompletion(issue)?.CollaboratorName;

  internal static Completion? ResolveCompletion(JsonObject issue)
  {
    var histories = issue["changelog"]?["histories"] as JsonArray ?? [];
    var ordered = histories.OfType<JsonObject>().Reverse().ToList();
    foreach (var history in ordered)
    {
      var markedDevelopmentComplete = (history["items"] as JsonArray ?? []).OfType<JsonObject>().Any(change =>
      {
        if (!string.Equals(change["field"]?.GetValue<string>(), "status", StringComparison.OrdinalIgnoreCase)) return false;
        return JiraDevelopmentCompletion.Normalize(change["toString"]?.GetValue<string>()) == "desenvolvimento concluido";
      });
      if (markedDevelopmentComplete && ResolveHistory(history) is { } development) return development;
    }
    foreach (var history in ordered)
    {
      var closed = (history["items"] as JsonArray ?? []).OfType<JsonObject>().Any(change =>
      {
        if (!string.Equals(change["field"]?.GetValue<string>(), "status", StringComparison.OrdinalIgnoreCase)) return false;
        return JiraDevelopmentCompletion.Normalize(change["toString"]?.GetValue<string>()) is
          "concluido" or "closed" or "done" or "fechado" or "teste de aceitacao concluido";
      });
      if (closed && ResolveHistory(history) is { } completion) return completion;
    }

    return null;
  }

  private static Completion? ResolveHistory(JsonObject history)
  {
    if (!DateTimeOffset.TryParse(history["created"]?.GetValue<string>(), out var completedAt)) return null;
    var author = history["author"];
    var name = author?["displayName"]?.GetValue<string>() ?? author?["name"]?.GetValue<string>();
    return string.IsNullOrWhiteSpace(name) ? null : new Completion(name, completedAt);
  }

  internal static string? CurrentAssignee(JsonObject issue) =>
    issue["fields"]?["assignee"]?["displayName"]?.GetValue<string>() ??
    issue["fields"]?["assignee"]?["name"]?.GetValue<string>();
}
