using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

[Collection("mongo")]
public class DatadogRumMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task RestrictsLegacyScriptToTotvsWithVersionedSnapshotAndIdempotentSkillUpdate()
  {
    var projects = fixture.Reset<BsonDocument>("projects");
    var scripts = fixture.Reset<BsonDocument>("db_scripts");
    var versions = fixture.Reset<BsonDocument>("db_script_versions");
    var runs = fixture.Reset<BsonDocument>("db_script_runs");
    var skills = fixture.Reset<BsonDocument>("skills");
    var projectId = M062_DbScripts.Id();
    await projects.InsertOneAsync(new BsonDocument { { "_id", projectId }, { "slug", "hr-peoplebudget" } });
    await skills.InsertOneAsync(new BsonDocument { { "name", "datadog-monitoring" }, { "content", "Personalizado\n\n" + M093_DatadogRumAccessExtraction.Instruction } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    await new M093_DatadogRumAccessExtraction().UpAsync(context);
    var legacy = await scripts.Find(new BsonDocument("key", M093_DatadogRumAccessExtraction.ScriptKey)).SingleAsync();
    var pipeline = BsonDocument.Parse(legacy["steps"][0]["pipeline"].AsString);
    pipeline.Remove("tenantId"); pipeline.Remove("tenantName");
    legacy["steps"][0]["pipeline"] = pipeline.ToJson();
    legacy["name"] = "Nome personalizado";
    await scripts.ReplaceOneAsync(new BsonDocument("_id", legacy["_id"]), legacy);
    await runs.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "scriptId", legacy["_id"] }, { "status", "failed" } });
    var migration = new M094_DatadogTrhoTotvsTenant();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var updated = await scripts.Find(new BsonDocument("_id", legacy["_id"])).SingleAsync();
    Assert.Equal(2, updated["version"].AsInt32);
    Assert.Equal("Nome personalizado", updated["name"].AsString);
    var scoped = BsonDocument.Parse(updated["steps"][0]["pipeline"].AsString);
    Assert.Equal("TOTVS", scoped["tenantName"].AsString);
    Assert.False(string.IsNullOrWhiteSpace(scoped["tenantId"].AsString));
    Assert.Equal(2, await versions.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    Assert.Equal(1, await runs.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    var snapshot = await versions.Find(new BsonDocument("version", 2)).SingleAsync();
    Assert.Equal(updated["steps"], snapshot["snapshot"]["steps"]);
    Assert.Equal(BsonBinarySubType.UuidLegacy, snapshot["_id"].AsBsonBinaryData.SubType);
    var instruction = (await skills.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString;
    Assert.StartsWith("Personalizado", instruction);
    Assert.DoesNotContain("com todos os tenants RUM", instruction);
    Assert.Equal(1, instruction.Split(M094_DatadogTrhoTotvsTenant.Instruction).Length - 1);
  }

  [Fact]
  public async Task RegistersExtractionInThePortalWithCsuuidAndPreservesUserEditsOnReapply()
  {
    var projects = fixture.Reset<BsonDocument>("projects");
    var scripts = fixture.Reset<BsonDocument>("db_scripts");
    fixture.Reset<BsonDocument>("db_script_versions");
    var skills = fixture.Reset<BsonDocument>("skills");
    var projectId = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    await projects.InsertOneAsync(new BsonDocument { { "_id", projectId }, { "slug", "hr-peoplebudget" } });
    await skills.InsertOneAsync(new BsonDocument { { "name", "execute-scripts-db" }, { "content", "Conteudo personalizado" } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M093_DatadogRumAccessExtraction();
    await migration.UpAsync(context);
    var stored = await scripts.Find(new BsonDocument("key", M093_DatadogRumAccessExtraction.ScriptKey)).SingleAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, stored["_id"].AsBsonBinaryData.SubType);
    Assert.True(stored["isActive"].AsBoolean);
    Assert.Equal(projectId, stored["projectId"]);
    Assert.Equal("prod", Assert.Single(stored["environments"].AsBsonArray).AsString);
    Assert.True(stored["legacySource"].IsBsonNull);
    Assert.Equal("datadogRumViews", stored["steps"][0]["kind"].AsString);
    Assert.Contains("DRHOPERACAO-1183", stored["description"].AsString);
    var script = await new MongoDbScriptStore(fixture.Database).GetAsync(stored["_id"].AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy), default);
    Assert.True(script!.IsDatadog);
    Assert.False(script.Writes);
    Assert.Empty(DbScriptValidator.Validate(new(script.Key, script.Name, script.Description, script.Category,
      script.IsActive, script.Capabilities, script.Environments, script.Parameters, script.Steps)));
    await scripts.UpdateOneAsync(new BsonDocument("_id", stored["_id"]), new BsonDocument("$set", new BsonDocument("name", "Nome personalizado")));
    await migration.UpAsync(context);
    Assert.Equal(1, await scripts.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    Assert.Equal(1, await fixture.Database.GetCollection<BsonDocument>("db_script_versions").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    Assert.Equal("Nome personalizado", (await scripts.Find(new BsonDocument("_id", stored["_id"])).SingleAsync())["name"].AsString);
    var instruction = (await skills.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString;
    Assert.StartsWith("Conteudo personalizado", instruction);
    Assert.Equal(1, instruction.Split(M093_DatadogRumAccessExtraction.Instruction).Length - 1);
  }
}
