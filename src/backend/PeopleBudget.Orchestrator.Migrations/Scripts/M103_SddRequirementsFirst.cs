using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Atualiza o catalogo SDD, preservando execucoes e personalizacoes alheias ao fluxo.</summary>
public sealed class M103_SddRequirementsFirst : IMigration
{
  public string Version => "1.102.0";
  public string Name => "SDD inicia nos requisitos, reutiliza certeza >= 80% e paraleliza implementadores";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var workflows = context.Database.GetCollection<BsonDocument>("workflows");
    var seed = SeedResources.ReadArray("workflows.json").OfType<BsonDocument>().Single(w => w.GetValue("catalogKey", "") == "sdd-simple");
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    var existingAgents = await agents.Find(Builders<BsonDocument>.Filter.In("name",
      new[] { "RequirementsAnalyst", "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer", "ProductOwnerFinal" })).ToListAsync();
    foreach (var original in await workflows.Find(new BsonDocument("catalogKey", "sdd-simple")).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      var steps = seed["steps"].DeepClone().AsBsonArray;
      foreach (var step in steps.OfType<BsonDocument>())
      {
        if (step.GetValue("stepType", "") != "Join")
        {
          var agent = existingAgents.SingleOrDefault(a => a["name"] == step["agentName"])
            ?? throw new InvalidOperationException($"Agente SDD ausente: {step["agentName"]}.");
          step["agentId"] = agent["_id"];
        }
        step["workflowId"] = original["_id"];
      }
      updated["steps"] = steps;
      foreach (var key in new[] { "description", "parallelFanOut", "humanHandoffsRequired" }) updated[key] = seed[key];
      if (updated.Equals(original)) continue;
      var active = new BsonDocument { { "workflowId", original["_id"] }, { "status", new BsonDocument("$in",
        new BsonArray { "Pending", "Running", "AwaitingApproval", 1, 2, 6 }) } };
      if (await context.Database.GetCollection<BsonDocument>("executions").Find(active).AnyAsync())
        throw new InvalidOperationException("Ha execucao SDD ativa. Encerre-a por decisao humana antes de trocar a numeracao do grafo; nenhum historico foi convertido.");
      updated["updatedAt"] = DateTime.UtcNow;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version)
        version["patch"] = version.GetValue("patch", 0).ToInt32() + 1;
      if ((await workflows.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
        throw new InvalidOperationException("Workflow SDD alterado concorrentemente.");
    }
    var policy = SeedResources.ReadResourceText("runtime-template:sdd-requirements-routing.md").Trim();
    var analystSeed = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Single(a => a["name"] == "RequirementsAnalyst");
    foreach (var original in existingAgents.Where(a => a["name"] == "RequirementsAnalyst"))
    {
      var updated = original.DeepClone().AsBsonDocument;
      var instructions = updated.GetValue("instructions", new BsonArray()).AsBsonArray;
      var managed = instructions.OfType<BsonDocument>().SingleOrDefault(i => i.GetValue("category", "") == "sdd-requirements-routing");
      if (managed is null)
      {
        managed = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "agentId", original["_id"] },
          { "category", "sdd-requirements-routing" }, { "order", 98 }, { "projectId", BsonNull.Value } };
        instructions.Add(managed);
      }
      managed["content"] = policy;
      updated["instructions"] = instructions;
      var sections = updated.GetValue("sectionData", new BsonDocument()).AsBsonDocument;
      foreach (var key in new[] { "contexto", "tarefa", "handoff" }) sections[key] = analystSeed["sectionData"][key];
      updated["sectionData"] = sections;
      var fields = updated.GetValue("fields", new BsonArray()).AsBsonArray;
      foreach (var field in analystSeed["fields"].AsBsonArray.OfType<BsonDocument>())
      {
        var current = fields.OfType<BsonDocument>().FirstOrDefault(f => f["name"] == field["name"]);
        if (current is null) fields.Add(field.DeepClone());
        else if (field["name"] == "aderencia_refinamento") current["description"] = field["description"];
      }
      updated["fields"] = fields;
      if (updated.Equals(original)) continue;
      updated["updatedAt"] = DateTime.UtcNow;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version)
        version["patch"] = version.GetValue("patch", 0).ToInt32() + 1;
      if ((await agents.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
        throw new InvalidOperationException("Analista alterado concorrentemente ao publicar SDD.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar historico do catalogo SDD.");
}
