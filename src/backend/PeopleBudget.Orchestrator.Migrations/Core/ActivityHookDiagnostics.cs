using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public static class ActivityHookDiagnostics
{
  public static async Task WriteAsync(IMongoDatabase database, Guid activityId, string outputPath)
  {
    var id = new BsonBinaryData(activityId, GuidRepresentation.CSharpLegacy);
    var executions = await database.GetCollection<BsonDocument>("executions").Find(new BsonDocument("activityId", id))
      .Project<BsonDocument>(new BsonDocument { { "activityId", 1 }, { "activityName", 1 }, { "workflowName", 1 },
        { "statusName", 1 }, { "driver", 1 }, { "startedAt", 1 }, { "completedAt", 1 },
        { "stepRuns.agentName", 1 }, { "stepRuns.stepOrder", 1 }, { "stepRuns.executionMode", 1 },
        { "stepRuns.startedAt", 1 }, { "stepRuns.endedAt", 1 },
        { "actions.actionType", 1 }, { "actions.target", 1 }, { "actions.status", 1 },
        { "actions.output", 1 }, { "actions.error", 1 }, { "actions.startedAt", 1 } }).ToListAsync();
    foreach (var execution in executions)
      execution["actions"] = new BsonArray(execution.GetValue("actions", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
        .Where(a => new[] { "mongo_review_guard", "commit_no_verify_enforcer", "ascii_markdown_guard" }
          .Any(hook => a.GetValue("target", "").AsString.Contains(hook, StringComparison.Ordinal)
            || a.GetValue("actionType", "").AsString.Contains(hook, StringComparison.Ordinal))));
    var document = new BsonDocument { { "activityId", id }, { "executions", new BsonArray(executions) } };
    var path = Path.GetFullPath(outputPath);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    await File.WriteAllTextAsync(path, document.ToJson(new MongoDB.Bson.IO.JsonWriterSettings
      { Indent = true, OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson }), new System.Text.UTF8Encoding(false));
    Console.WriteLine($"Diagnostico somente leitura: {executions.Count} execucao(oes); {executions.Sum(e => e["actions"].AsBsonArray.Count)} evento(s) de hooks.");
  }
}
