using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Publica a retomada de CAs no catalogo sem decidir gates de execucoes existentes.</summary>
public sealed class M097_AcceptanceCriteriaRework : IMigration
{
  public string Version => "1.96.0";
  public string Name => "ExpertDeveloper: conferir CAs e retomar pendencias na mesma tentativa";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var now = DateTime.UtcNow;
    await context.Database.GetCollection<BsonDocument>("prompt_templates").UpdateOneAsync(
      new BsonDocument("name", AgentPromptTemplateNames.AcceptanceCriteriaRework), Builders<BsonDocument>.Update
        .SetOnInsert("_id", M062_DbScripts.Id()).SetOnInsert("name", AgentPromptTemplateNames.AcceptanceCriteriaRework)
        .SetOnInsert("displayName", "Retomar criterios de aceite pendentes")
        .SetOnInsert("content", SeedResources.ReadResourceText("runtime-template:acceptance-criteria-rework.md"))
        .SetOnInsert("description", "Retomada dirigida de CAs antes de encerrar a tentativa do desenvolvedor.")
        .SetOnInsert("groupBy", "Agents").SetOnInsert("tooltip", "Mesma execucao, etapa e tentativa.")
        .SetOnInsert("version", "v1").SetOnInsert("isActive", true).SetOnInsert("projectId", BsonNull.Value)
        .SetOnInsert("createdBy", M062_DbScripts.Id(M062_DbScripts.SystemUser)).SetOnInsert("createdAt", now)
        .SetOnInsert("updatedBy", BsonNull.Value).SetOnInsert("updatedAt", now), new UpdateOptions { IsUpsert = true });
    var policy = SeedResources.ReadResourceText("runtime-template:acceptance-criteria-policy.md").Trim();
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(new BsonDocument("name", "ExpertDeveloper")).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      var instructions = updated.GetValue("instructions", new BsonArray()).AsBsonArray;
      var instruction = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == M077_ExecutionChecklist.Category);
      if (instruction is null)
      {
        instruction = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "agentId", original["_id"] },
          { "category", M077_ExecutionChecklist.Category }, { "order", 97 }, { "projectId", BsonNull.Value }, { "content", "" } };
        instructions.Add(instruction);
      }
      var content = instruction.GetValue("content", "").AsString;
      if (content.Contains(policy, StringComparison.Ordinal)) continue;
      instruction["content"] = content.TrimEnd() + "\n\n" + policy;
      updated["instructions"] = instructions;
      updated["updatedAt"] = now;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      if ((await agents.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
        throw new InvalidOperationException("Agente alterado concorrentemente ao publicar a retomada dos CAs.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar evidencias dos CAs, personalizacoes e decisoes humanas.");
}
