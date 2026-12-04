using System.Text;
using System.Text.Json;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>Contrato JSONL/ACP observado no Kiro CLI 3.1.0, motor V3.</summary>
public static class KiroRunOutput
{
  public static KiroRunResult? Read(string raw)
  {
    var documents = new List<JsonDocument>();
    try
    {
      foreach (var line in raw.Split('\n'))
      {
        try { documents.Add(JsonDocument.Parse(line)); }
        catch (JsonException) { }
      }
      return Parse(documents);
    }
    finally { foreach (var document in documents) document.Dispose(); }
  }

  internal static KiroRunResult? Parse(IReadOnlyList<JsonDocument> events)
  {
    var recognized = false;
    var chunks = new StringBuilder();
    string? sessionId = null, finalText = null, failure = null;
    var finished = false;
    var success = false;
    decimal? credits = null;
    var creditTurns = new HashSet<string>(StringComparer.Ordinal);
    foreach (var document in events)
    {
      var root = document.RootElement;
      var kind = Text(root, "type");
      if (kind is not ("runStarted" or "sessionUpdate" or "runFinished" or "runInterrupted" or "runError")) continue;
      recognized = true;
      if (Child(root, "data") is not { } data) continue;
      sessionId = Text(data, "sessionId") ?? sessionId;
      if (kind is "runFinished" or "runInterrupted" or "runError")
      {
        finished = true;
        success = kind == "runFinished" && Text(data, "status") == "success"
          && Text(data, "stopReason") == "end_turn"
          && !(data.TryGetProperty("finalTextTruncated", out var truncated) && truncated.ValueKind == JsonValueKind.True);
        finalText = Text(data, "finalText");
        failure = Text(data, "message") ?? Text(data, "error") ?? Text(data, "status") ?? kind;
      }
      if (Child(data, "update") is not { } update) continue;
      if (Text(update, "sessionUpdate") == "agent_message_chunk" && Child(update, "content") is { } content
        && Text(content, "type") == "text") chunks.Append(Text(content, "text"));
      if (Child(update, "_meta") is not { } meta || Child(meta, "kiro") is not { } kiro
        || Text(kiro, "kind") != "turn_completion"
        || !kiro.TryGetProperty("promptTurnSummaries", out var summaries) || summaries.ValueKind != JsonValueKind.Array) continue;
      if (!creditTurns.Add(Text(kiro, "executionId") ?? "current-turn")) continue;
      decimal measured = 0;
      var hasCredits = false;
      foreach (var summary in summaries.EnumerateArray())
        if (Text(summary, "unit") == "credit" && summary.TryGetProperty("usage", out var usage)
          && usage.ValueKind == JsonValueKind.Number && usage.TryGetDecimal(out var amount) && amount >= 0) { measured += amount; hasCredits = true; }
      if (hasCredits) credits = (credits ?? 0) + measured;
    }
    return recognized ? new(sessionId, finalText ?? chunks.ToString(), finished && success,
      finished ? failure : "Stream Kiro encerrado sem evento terminal.", credits) : null;
  }

  private static JsonElement? Child(JsonElement element, string name)
    => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
      && value.ValueKind == JsonValueKind.Object ? value : null;

  private static string? Text(JsonElement element, string name)
    => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
      && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>Creditos Kiro sao medidos por turno e nao representam tokens nem dolares.</summary>
public sealed record KiroRunResult(string? SessionId, string Text, bool Succeeded, string? Failure, decimal? Credits)
{
  public CliJsonRunParse AsCommonResult() => new(Succeeded ? Text : $"Kiro: {Failure}\n{Text}", null);
}
