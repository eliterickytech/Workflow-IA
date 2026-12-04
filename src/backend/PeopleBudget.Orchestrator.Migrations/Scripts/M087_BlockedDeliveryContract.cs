using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M087_BlockedDeliveryContract : IMigration
{
  public string Version => "1.86.0";
  public string Name => "Entrega bloqueada sem arquivos alterados e reparo parcial preservando valores validos";
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.In("name", new[] { "ExpertDeveloper", "FrontendSpecialist" })).ToListAsync())
    {
      var fields = agent.GetValue("fields", new BsonArray()).AsBsonArray;
      var files = fields.OfType<BsonDocument>().FirstOrDefault(f => f.GetValue("name", "") == "arquivos_tocados");
      if (files is null) continue;
      files["emptyAllowedWhen"] = new BsonDocument { { "field", "entrega_status" }, { "value", "bloqueado" }, { "evidenceField", "entrega_pendencia" } };
      const string explanation = "Lista vazia e permitida somente em entrega_status bloqueado com entrega_pendencia preenchida. Informe apenas arquivos realmente alterados nesta tentativa; nunca invente arquivos para satisfazer o contrato.";
      var description = files.GetValue("description", "").AsString;
      if (!description.Contains(explanation, StringComparison.Ordinal)) files["description"] = description.TrimEnd() + "\n" + explanation;
      await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]), Builders<BsonDocument>.Update.Set("fields", fields).Set("updatedAt", DateTime.UtcNow));
    }
    await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .UpdateManyAsync(new BsonDocument("name", AgentPromptTemplateNames.CliContractRepair), Builders<BsonDocument>.Update
        .Set("content", SeedResources.ReadResourceText("runtime-template:cli-contract-repair.md"))
        .Set("version", "v2").Set("updatedAt", DateTime.UtcNow));
  }
  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar declaracoes de bloqueio e evidencias.");
}
