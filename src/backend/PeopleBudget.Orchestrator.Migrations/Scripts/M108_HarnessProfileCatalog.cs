using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M108_HarnessProfileCatalog : IMigration
{
  public string Version => "1.107.0";
  public string Name => "Cataloga a configuracao do perfil global do Workflow AI";

  private const string Seed = "harness-profile:default.json";
  private static FilterDefinition<BsonDocument> ProfileFilter
    => Builders<BsonDocument>.Filter.Eq("name", UserHarnessCatalog.TemplateName);

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var content = SeedResources.ReadResourceText(Seed);
    _ = new UserHarnessCatalog(content);
    var now = DateTime.UtcNow;
    var seed = new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "displayName", "Workflow AI no perfil do usuario" },
      { "content", content },
      { "version", "v1" },
      { "description", "Hooks e arquivos compartilhados instalados pela Sincronizacao do Ambiente." },
      { "groupBy", "harness-profile" },
      { "tooltip", "" },
      { "createdBy", new BsonBinaryData(new Guid("22222222-2222-2222-2222-222222222222"), GuidRepresentation.CSharpLegacy) },
      { "updatedBy", BsonNull.Value },
      { "isActive", true },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "updatedAt", now },
      { "provenance", BsonNull.Value }
    };
    await templates.UpdateOneAsync(ProfileFilter, new BsonDocument("$setOnInsert", seed), new UpdateOptions { IsUpsert = true });
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var unchanged = Builders<BsonDocument>.Filter.Eq("content", SeedResources.ReadResourceText(Seed));
    await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteOneAsync(ProfileFilter & unchanged);
  }
}
