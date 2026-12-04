using System.Text.Json;
using System.Text.RegularExpressions;
using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public static class PromptConflictPolicy
{
  private static readonly JsonElement Rules = JsonDocument.Parse(SeedResources.ReadText("prompt_conflict_policy.json")).RootElement.Clone();

  public static string Rewrite(string text)
  {
    var result = text;
    foreach (var rule in Rules.GetProperty("replacements").EnumerateArray())
      result = result.Replace(rule.GetProperty("from").GetString()!, rule.GetProperty("to").GetString()!, StringComparison.Ordinal);
    result = Regex.Replace(result, @"\.\./prompt/[a-z-]+\.instructions\.md", "_shared/templates/agents/prompt/_skeleton.instructions.md");
    result = Regex.Replace(result, @"(?m)^8\. Feche a SUA entrega[^\r\n]*", Rules.GetProperty("deliveryStep").GetString()!);
    if ((result.Contains("# Relatorio de Implementacao", StringComparison.Ordinal) || result.Contains("# Relatorio de Operacoes", StringComparison.Ordinal))
        && !result.Contains(BlockedOutput, StringComparison.Ordinal))
      result = result.TrimEnd() + "\n\n" + BlockedOutput + "\n";
    return result;
  }

  public static void RewriteAgent(BsonDocument agent)
  {
    if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument sections)
      foreach (var key in sections.Names.ToList())
        if (sections[key].IsString) sections[key] = Rewrite(sections[key].AsString);

    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
    foreach (var instruction in instructions.OfType<BsonDocument>())
      if (instruction.GetValue("content", BsonNull.Value).IsString)
        instruction["content"] = Rewrite(instruction["content"].AsString);

    if (agent.GetValue("name", "").AsString is "ExpertDeveloper" or "FrontendSpecialist")
    {
      var order = 95;
      foreach (var policy in Rules.GetProperty("implementerInstructions").EnumerateObject())
      {
        var block = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == policy.Name);
        if (block is null)
        {
          block = new BsonDocument
          {
            { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
            { "agentId", agent["_id"] }, { "category", policy.Name }, { "order", order },
            { "projectId", BsonNull.Value }, { "provenance", BsonNull.Value }
          };
          instructions.Add(block);
        }
        block["content"] = policy.Value.GetString();
        order++;
      }
    }
    agent["instructions"] = instructions;
  }

  public static string BlockedOutput => Rules.GetProperty("blockedOutput").GetString()!;
}
