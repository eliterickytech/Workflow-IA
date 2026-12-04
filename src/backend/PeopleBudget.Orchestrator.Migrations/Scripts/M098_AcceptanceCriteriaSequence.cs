using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Publica os pre-requisitos sem alterar resultados ou gates de execucoes existentes.</summary>
public sealed class M098_AcceptanceCriteriaSequence : IMigration
{
  public string Version => "1.97.0";
  public string Name => "ExpertDeveloper: CA pendente mantem itens posteriores aguardando";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var policy = SeedResources.ReadResourceText("runtime-template:acceptance-criteria-sequence.md").Trim();
    var now = DateTime.UtcNow;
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
        throw new InvalidOperationException("Agente alterado concorrentemente ao publicar pre-requisitos dos CAs.");
    }
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    foreach (var original in await templates.Find(new BsonDocument("name", AgentPromptTemplateNames.AcceptanceCriteriaRework)).ToListAsync())
    {
      var content = original.GetValue("content", "").AsString;
      if (content.Contains(policy, StringComparison.Ordinal)) continue;
      var result = await templates.UpdateOneAsync(original, Builders<BsonDocument>.Update
        .Set("content", content.TrimEnd() + "\n\n" + policy).Set("updatedAt", now)
        .Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(original.GetValue("version", BsonNull.Value))));
      if (result.ModifiedCount != 1) throw new InvalidOperationException("Template alterado concorrentemente ao publicar pre-requisitos dos CAs.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar evidencias e decisoes humanas das execucoes.");
}
