using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Publica a divisao por agente sem reescrever historico, evidencias ou aprovacoes.</summary>
public sealed class M102_AgentDevelopmentPlans : IMigration
{
  public string Version => "1.101.0";
  public string Name => "Planos, tarefas e gates independentes para backend e frontend";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var policy = SeedResources.ReadResourceText("runtime-template:agent-development-plans.md").Trim();
    var common = SeedResources.ReadResourceText("runtime-template:stage-checklist.md");
    common = common[..common.IndexOf("ExpertDeveloper:", StringComparison.Ordinal)].TrimEnd();
    var instructionContent = common + "\n\n" + policy;
    var now = DateTime.UtcNow;
    var db = context.Database;
    var tools = await db.GetCollection<BsonDocument>("tools").Find(Builders<BsonDocument>.Filter.In("name",
      new[] { "checklist_get", "checklist_check", "checklist_set_steps" })).ToListAsync();
    var agents = db.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.In("name",
      new[] { "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer", "ProductOwnerFinal" })).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      var instructions = updated.GetValue("instructions", new BsonArray()).AsBsonArray;
      var instruction = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == M077_ExecutionChecklist.Category);
      if (instruction is null)
      {
        instruction = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "agentId", updated["_id"] },
          { "category", M077_ExecutionChecklist.Category }, { "order", 97 }, { "projectId", BsonNull.Value } };
        instructions.Add(instruction);
      }
      instruction["content"] = instructionContent;
      updated["instructions"] = instructions;
      var assigned = updated.GetValue("tools", new BsonArray()).AsBsonArray;
      foreach (var tool in tools.Where(t => t["name"] != "checklist_set_steps"
        || updated["name"] == "ExpertDeveloper" || updated["name"] == "FrontendSpecialist"))
      {
        var assignment = assigned.OfType<BsonDocument>().FirstOrDefault(a => a.GetValue("toolId", BsonNull.Value) == tool["_id"]);
        if (assignment is not null) assignment["isActive"] = true;
        else assigned.Add(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "toolId", tool["_id"] },
          { "isActive", true }, { "projectId", BsonNull.Value }, { "createdAt", now }, { "updatedAt", BsonNull.Value } });
      }
      updated["tools"] = assigned;
      if (updated.Equals(original)) continue;
      updated["updatedAt"] = now;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      if ((await agents.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
        throw new InvalidOperationException("Agente alterado concorrentemente ao publicar planos por repositorio.");
    }
    await AppendAsync(db.GetCollection<BsonDocument>("skills"), Builders<BsonDocument>.Filter.In("name",
      new[] { "git-pr-open", "code-review-quality-gate", "workflow-basic" }), policy, now);
    await AppendAsync(db.GetCollection<BsonDocument>("prompt_templates"), new BsonDocument("name", AgentPromptTemplateNames.AcceptanceCriteriaRework), policy, now);
    foreach (var tool in tools)
    {
      var name = tool["name"].AsString;
      var content = name switch
      {
        "checklist_set_steps" => "Registra o plano exclusivo do agente com stepOrder, stepRunId e criteria [{criterionId,tasks}]. Backend e frontend selecionam somente seus CAs e tarefas; ausencia de impacto exige justificativa humana.",
        "checklist_check" => "Marca tarefa task-N, CA ac-N ou item da propria etapa com stepOrder, stepRunId e evidencia. Cada agente possui escopo e aprovacao humana independentes.",
        _ => "Le criterios globais e stages com planos, tarefas, repositorios e aprovacoes independentes por agente."
      };
      if (tool.GetValue("content", "") == content) continue;
      await db.GetCollection<BsonDocument>("tools").UpdateOneAsync(tool, Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now));
    }
  }

  private static async Task AppendAsync(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, string policy, DateTime now)
  {
    foreach (var original in await collection.Find(filter).ToListAsync())
    {
      var content = original.GetValue("content", "").AsString;
      if (content.Contains(policy, StringComparison.Ordinal)) continue;
      if ((await collection.UpdateOneAsync(original, Builders<BsonDocument>.Update.Set("content", content.TrimEnd() + "\n\n" + policy).Set("updatedAt", now))).ModifiedCount != 1)
        throw new InvalidOperationException("Cadastro alterado concorrentemente ao publicar planos por agente.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar planos, evidencias e aprovacoes humanas.");
}
