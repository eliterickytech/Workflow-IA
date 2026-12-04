using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Infrastructure.MongoReview;

public static class MongoQueryShape
{
  public static string Redact(string json)
  {
    var root = JsonNode.Parse(json) ?? throw new ArgumentException("Consulta JSON obrigatoria.");
    return Clean(root).ToJsonString();
  }

  private static JsonNode Clean(JsonNode? value)
  {
    if (value is JsonObject obj)
    {
      var result = new JsonObject();
      foreach (var item in obj) result[item.Key] = Clean(item.Value);
      return result;
    }
    if (value is JsonArray array) return new JsonArray(array.Select(Clean).ToArray());
    if (value is JsonValue scalar && scalar.TryGetValue<string>(out var text) && text.StartsWith('$'))
      return JsonValue.Create(text)!;
    return JsonValue.Create(value is null ? "?null" : "?value")!;
  }
}
