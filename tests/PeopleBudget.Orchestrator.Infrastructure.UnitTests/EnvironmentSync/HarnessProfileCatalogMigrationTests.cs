using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.EnvironmentSync;

[Collection("mongo")]
public sealed class HarnessProfileCatalogMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client
    .GetDatabase("harness_profile_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task SeedsReadableCatalogAndPreservesPortalEditsOnRepeatedMigration()
  {
    var migration = new M108_HarnessProfileCatalog();
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    var repository = new MongoPromptTemplateRepository(_database);

    await migration.UpAsync(context);

    var template = await repository.GetByNameAsync(UserHarnessCatalog.TemplateName);
    Assert.NotNull(template);
    Assert.Null(template.ProjectId);
    var catalog = new UserHarnessCatalog(template.Content);
    Assert.NotNull(catalog.Hooks("codex")["SessionStart"]);
    Assert.Contains("AGENTS.md", catalog.FileContent(".github/copilot-instructions.md"));

    var collection = _database.GetCollection<BsonDocument>("prompt_templates");
    var filter = Builders<BsonDocument>.Filter.Eq("name", UserHarnessCatalog.TemplateName);
    var edited = template.Content.Replace("Em uma nova sessao local", "Ao iniciar o chat", StringComparison.Ordinal);
    await collection.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set("content", edited));
    await migration.UpAsync(context);

    Assert.Equal(1, await collection.CountDocumentsAsync(filter));
    var updated = Assert.IsType<Domain.Aggregates.PromptTemplate.PromptTemplate>(
      await repository.GetByNameAsync(UserHarnessCatalog.TemplateName));
    Assert.Contains("Ao iniciar o chat", new UserHarnessCatalog(updated.Content).FileContent(".github/copilot-instructions.md"));
  }

  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
}
