using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M105_BidirectionalLessonsSync : IMigration
{
  public string Version => "1.104.0";
  public string Name => "Sincronizacao bidirecional de licoes aprendidas";

  public Task UpAsync(IMongoMigrationContext context) => SetDirectionAsync(context, "Bidirectional");
  public Task DownAsync(IMongoMigrationContext context) => SetDirectionAsync(context, "FileToDb");

  private static Task SetDirectionAsync(IMongoMigrationContext context, string direction)
    => context.Database.GetCollection<BsonDocument>("catalog_families").UpdateOneAsync(
      new BsonDocument("name", "lessons-learned"),
      new BsonDocument("$set", new BsonDocument { { "direction", direction }, { "updatedAt", DateTime.UtcNow } }));
}
