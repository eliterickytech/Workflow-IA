using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M078_PromptCompositionConflicts : IMigration
{
  public string Version => "1.77.0";
  public string Name => "Prompts coerentes: gates do runtime, capacidades reais e contratos condicionais";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    await RewriteAgentsAsync(db.GetCollection<BsonDocument>("agents"), now);
    await RewriteContentAsync(db.GetCollection<BsonDocument>("shared_instructions"), FilterDefinition<BsonDocument>.Empty, now, false);
    await RewriteContentAsync(db.GetCollection<BsonDocument>("prompt_templates"), Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression(@"^_shared/templates/agents/")), now, true);
    await RewriteContentAsync(db.GetCollection<BsonDocument>("catalog_files"), Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression(@"^_shared/(templates/agents|instructions|guardrails|agents)/")), now, false);
    await SeedTemplatesAsync(db.GetCollection<BsonDocument>("prompt_templates"), now);
  }

  private static async Task RewriteAgentsAsync(IMongoCollection<BsonDocument> agents, DateTime now)
  {
    foreach (var original in await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      PromptConflictPolicy.RewriteAgent(updated);
      if (original.Equals(updated)) continue;
      var update = Builders<BsonDocument>.Update.Set("instructions", updated["instructions"]).Set("updatedAt", now);
      if (updated.TryGetValue("sectionData", out var sections)) update = update.Set("sectionData", sections);
      if (original.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
      {
        var next = version.DeepClone().AsBsonDocument;
        next["patch"] = next["patch"].ToInt32() + 1;
        update = update.Set("version", next);
      }
      await agents.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", original["_id"]), update);
    }
  }

  private static async Task RewriteContentAsync(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, DateTime now, bool versioned)
  {
    foreach (var original in await collection.Find(filter).ToListAsync())
    {
      if (original.GetValue("content", BsonNull.Value) is not BsonString value) continue;
      var content = PromptConflictPolicy.Rewrite(value.AsString);
      if (content == value.AsString) continue;
      var update = Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now);
      if (versioned) update = update.Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(original.GetValue("version", BsonNull.Value)));
      await collection.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", original["_id"]), update);
    }
  }

  private static async Task SeedTemplatesAsync(IMongoCollection<BsonDocument> templates, DateTime now)
  {
    var prefix = "agent-template:";
    foreach (var resource in typeof(SeedResources).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
    {
      var name = "_shared/templates/agents/" + resource[prefix.Length..].Replace('\\', '/');
      var filter = Builders<BsonDocument>.Filter.Eq("name", name) & Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value);
      var current = await templates.Find(filter).FirstOrDefaultAsync();
      if (current is not null) continue;
      await templates.InsertOneAsync(new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "name", name }, { "displayName", name }, { "content", SeedResources.ReadResourceText(resource) },
        { "version", "v2" }, { "description", "Template de agente com responsabilidades e contratos explicitos." },
        { "groupBy", "file-template" }, { "tooltip", "" },
        { "createdBy", new BsonBinaryData(new Guid("22222222-2222-2222-2222-222222222222"), GuidRepresentation.CSharpLegacy) },
        { "updatedBy", BsonNull.Value }, { "isActive", true }, { "projectId", BsonNull.Value },
        { "createdAt", now }, { "updatedAt", now }, { "provenance", BsonNull.Value }
      });
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("O rollback dos textos exige restaurar o snapshot do catalogo; nao sobrescrever edicoes posteriores.");
}
