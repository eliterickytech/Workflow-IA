using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M099_AcceptanceScopeApproval : IMigration
{
  public string Version => "1.98.0";
  public string Name => "Gate apos o item 2: humano aprova os CAs que seguem para o diff";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var policy = SeedResources.ReadResourceText("runtime-template:acceptance-scope-approval.md").Trim();
    var now = DateTime.UtcNow;
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.In("name", new[] { "ExpertDeveloper", "CodeReviewer", "ProductOwnerFinal" })).ToListAsync())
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
        throw new InvalidOperationException("Agente alterado concorrentemente ao publicar o gate do plano.");
    }
    await AppendAsync(context.Database.GetCollection<BsonDocument>("prompt_templates"), new BsonDocument("name", AgentPromptTemplateNames.AcceptanceCriteriaRework), policy, now);
    await AppendAsync(context.Database.GetCollection<BsonDocument>("skills"), Builders<BsonDocument>.Filter.In("name",
      new[] { "git-pr-open", "code-review-quality-gate", "workflow-basic", "workflow-sdd-simple" }), policy, now);
  }

  private static async Task AppendAsync(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, string policy, DateTime now)
  {
    foreach (var original in await collection.Find(filter).ToListAsync())
    {
      var content = original.GetValue("content", "").AsString;
      if (content.Contains(policy, StringComparison.Ordinal)) continue;
      if ((await collection.UpdateOneAsync(original, Builders<BsonDocument>.Update.Set("content", content.TrimEnd() + "\n\n" + policy).Set("updatedAt", now))).ModifiedCount != 1)
        throw new InvalidOperationException("Cadastro alterado concorrentemente ao publicar o escopo aprovado.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar aprovacoes humanas e historico do escopo dos CAs.");
}
