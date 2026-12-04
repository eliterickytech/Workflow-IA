using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Desativa a familia de memorias sem remover documentos; separa licoes aprendidas.</summary>
public sealed class M101_SyncLessonsWithoutMemories : IMigration
{
  public string Version => "1.100.0";
  public string Name => "Sincronizacao de licoes aprendidas sem memorias";
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var families = context.Database.GetCollection<BsonDocument>("catalog_families");
    await families.UpdateManyAsync(new BsonDocument("name", "memory"),
      new BsonDocument("$set", new BsonDocument { { "isActive", false }, { "updatedAt", DateTime.UtcNow } }));
    await families.UpdateOneAsync(new BsonDocument("name", "lessons-learned"), new BsonDocument("$setOnInsert", new BsonDocument {
      { "_id", new BsonBinaryData(Guid.Parse("d082e118-8732-4d41-bd50-052c5dcd6503"), GuidRepresentation.CSharpLegacy) },
      { "name", "lessons-learned" }, { "displayName", "Licoes aprendidas das atividades" },
      { "direction", "FileToDb" }, { "trigger", "Always" }, { "isActive", true },
      { "createdAt", DateTime.UtcNow }, { "createdBy", new BsonBinaryData(Guid.Empty, GuidRepresentation.CSharpLegacy) },
      { "updatedAt", BsonNull.Value }, { "updatedBy", BsonNull.Value }
    }), new UpdateOptions { IsUpsert = true });
  }
  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Nao reativar sincronizacao de memorias automaticamente; preservar dados e historico.");
}
