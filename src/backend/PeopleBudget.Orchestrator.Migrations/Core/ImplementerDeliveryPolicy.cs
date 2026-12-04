using System.Text.Json;
using System.Text.RegularExpressions;
using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public static class ImplementerDeliveryPolicy
{
  private static readonly JsonElement Policy = JsonDocument.Parse(SeedResources.ReadText("implementer_delivery_policy.json")).RootElement.Clone();
  public static string Text(string key) => Policy.GetProperty(key).GetString()!;
  public static readonly string[] SharedSkills = ["git-branch-setup", "git-pr-open", "pr-azure-devops", "pr-github", "pr-gitlab", "pr-bitbucket"];

  public static void RewriteAgent(BsonDocument agent, IReadOnlyDictionary<string, BsonValue> skills, DateTime now)
  {
    var name = agent.GetValue("name", "").AsString;
    if (name is not ("ExpertDeveloper" or "FrontendSpecialist")) return;
    var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
    var instruction = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == "subagente-devops");
    if (instruction is null)
    {
      instruction = new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "agentId", agent["_id"] }, { "category", "subagente-devops" }, { "order", 95 }, { "projectId", BsonNull.Value }, { "provenance", BsonNull.Value } };
      instructions.Add(instruction);
    }
    instruction["content"] = Text("instruction");
    agent["instructions"] = instructions;
    if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument sections)
    {
      var task = sections.GetValue("tarefa", "").AsString;
      if (!task.Contains(Text("preparation"), StringComparison.Ordinal)) task = Text("preparation") + "\n" + task;
      sections["tarefa"] = Regex.Replace(task, @"(?m)^8\.[^\r\n]*", Text("delivery"));
      var context = sections.GetValue("contexto", "").AsString;
      if (!context.Contains(Text("context"), StringComparison.Ordinal)) sections["contexto"] = context.TrimEnd() + "\n" + Text("context");
    }
    var refs = agent.GetValue("skills", new BsonArray()).AsBsonArray;
    var required = SharedSkills.Append(name == "ExpertDeveloper" ? "backend-pr-description" : "frontend-pr-description");
    foreach (var skillName in required)
    {
      if (!skills.TryGetValue(skillName, out var id)) continue;
      var existing = refs.OfType<BsonDocument>().FirstOrDefault(r => r.GetValue("skillId", BsonNull.Value).Equals(id)
        && r.GetValue("projectId", BsonNull.Value).Equals(agent.GetValue("projectId", BsonNull.Value)));
      if (existing is not null) { existing["isActive"] = true; continue; }
      refs.Add(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "skillId", id }, { "isActive", true }, { "projectId", agent.GetValue("projectId", BsonNull.Value) }, { "createdAt", now } });
    }
    agent["skills"] = refs;
  }
}
