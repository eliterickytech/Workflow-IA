using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

[Collection("mongo")]
public sealed class ValueClassExtractionTests(MongoFixture fixture)
{
  private async Task<(MongoDbScriptStore Store, DbScript Script)> RegisterAsync()
  {
    var projects = fixture.Reset<BsonDocument>("projects");
    fixture.Reset<BsonDocument>("db_scripts");
    fixture.Reset<BsonDocument>("db_script_versions");
    fixture.Reset<BsonDocument>("db_script_runs");
    await projects.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "slug", "hr-peoplebudget" } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    await new M096_ValueClassExtraction().UpAsync(context);
    var doc = await fixture.Database.GetCollection<BsonDocument>("db_scripts")
      .Find(new BsonDocument("key", M096_ValueClassExtraction.ScriptKey)).SingleAsync();
    var store = new MongoDbScriptStore(fixture.Database);
    var script = await store.GetAsync(doc["_id"].AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy), default);
    return (store, script!);
  }

  [Fact]
  public async Task MigrationRegistersReadOnlyScriptWithCsuuidAndPreservesEditsOnReapply()
  {
    var (_, script) = await RegisterAsync();
    Assert.True(script.IsActive);
    Assert.False(script.Writes);
    Assert.Equal(new[] { "dev", "prod" }, script.Environments);
    Assert.Empty(DbScriptValidator.Validate(new(script.Key, script.Name, script.Description, script.Category,
      script.IsActive, script.Capabilities, script.Environments, script.Parameters, script.Steps)));
    var scripts = fixture.Database.GetCollection<BsonDocument>("db_scripts");
    var stored = await scripts.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, stored["_id"].AsBsonBinaryData.SubType);
    await scripts.UpdateOneAsync(new BsonDocument("_id", stored["_id"]), Builders<BsonDocument>.Update.Set("name", "Nome personalizado"));
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    await new M096_ValueClassExtraction().UpAsync(context);
    Assert.Equal("Nome personalizado", (await scripts.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["name"].AsString);
    var versions = await fixture.Database.GetCollection<BsonDocument>("db_script_versions").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, Assert.Single(versions)["_id"].AsBsonBinaryData.SubType);
    Assert.Equal(1, versions[0]["version"].AsInt32);
  }

  [Theory]
  [InlineData(null, false, 3)]
  [InlineData(false, true, 1)]
  [InlineData(true, true, 1)]
  public async Task ExtractsOriginalLayoutWithOptionalFiltersAndMissingEmployer(bool? active, bool groupFilter, int expectedRows)
  {
    var (store, script) = await RegisterAsync();
    var projectId = script.ProjectId!.Value;
    var employer = M062_DbScripts.Id();
    var group = Guid.NewGuid();
    var employers = fixture.Reset<BsonDocument>("Employer");
    var classes = fixture.Reset<BsonDocument>("ValueClass");
    await employers.InsertOneAsync(new BsonDocument { { "_id", employer }, { "LegalName", "Empresa; teste" } });
    await classes.InsertManyAsync(new[]
    {
      new BsonDocument { { "_id", M062_DbScripts.Id() }, { "EmployerId", employer }, { "CompanyGroupId", M062_DbScripts.Id(group) },
        { "Number", " 002 " }, { "Code", "C2" }, { "Name", "Descricao \"dois\"" }, { "Active", false } },
      new BsonDocument { { "_id", M062_DbScripts.Id() }, { "EmployerId", employer }, { "CompanyGroupId", M062_DbScripts.Id(group) },
        { "Number", " 001 " }, { "Code", "C1" }, { "Name", "Descricao um" }, { "Active", true } },
      new BsonDocument { { "_id", M062_DbScripts.Id() }, { "EmployerId", M062_DbScripts.Id() },
        { "CompanyGroupId", M062_DbScripts.Id() }, { "Active", true } }
    });
    var environments = Substitute.For<IProductDatabaseEnvironments>();
    environments.OpenAsync(projectId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(
      new ProductDatabaseSession("dev", null!, [new ProductDatabaseTenant("Teste", "TESTE", fixture.Database.DatabaseNamespace.DatabaseName, true)]));
    var opener = Substitute.For<IDbScriptDatabaseOpener>();
    opener.OpenAsync(projectId, "dev", fixture.Database.DatabaseNamespace.DatabaseName, Arg.Any<CancellationToken>()).Returns(fixture.Database);
    var service = new DbScriptService(store, new DbScriptRunQueue(), new NullDbScriptRunNotifier(), environments, Substitute.For<IProjectRepository>());
    var executor = new DbScriptExecutor(store, new NullDbScriptRunNotifier(), opener, NullLogger<DbScriptExecutor>.Instance);
    var values = new Dictionary<string, JsonElement>();
    if (active.HasValue) values.Add("Active", JsonSerializer.SerializeToElement(active.Value));
    if (groupFilter) values.Add("CompanyGroupId", JsonSerializer.SerializeToElement(group));
    var output = Path.Combine(Path.GetTempPath(), $"value-class-tests-{Guid.NewGuid():N}");
    Directory.CreateDirectory(output);
    try
    {
      var run = await service.StartRunAsync(new(projectId, script.Key, "dev", "TESTE", values,
        DbScriptRunModes.Extract, null, null, output, "teste"), new(Guid.NewGuid(), true), default);
      await executor.ExecuteAsync(run.Id, default);
      var result = (await store.GetRunAsync(run.Id, default))!;
      Assert.Equal(DbScriptRunStatuses.Succeeded, result.Status);
      Assert.Equal(100, result.Progress.Percent);
      var file = Assert.Single(result.Files);
      Assert.Equal(expectedRows, file.Rows);
      var lines = await File.ReadAllLinesAsync(file.Path);
      Assert.Equal("Empresa;Codigo (Number);Code;Descricao;Ativo", lines[0]);
      Assert.Equal(expectedRows + 1, lines.Length);
      if (active is null)
      {
        Assert.Equal(";;;;Sim", lines[1]);
        Assert.Equal("\"Empresa; teste\";001;C1;Descricao um;Sim", lines[2]);
        Assert.Equal("\"Empresa; teste\";002;C2;\"Descricao \"\"dois\"\"\";Nao", lines[3]);
      }
      else
        Assert.EndsWith(active.Value ? ";001;C1;Descricao um;Sim" : ";002;C2;\"Descricao \"\"dois\"\"\";Nao", lines[1]);
      Assert.Equal(3, await classes.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    }
    finally
    {
      Directory.Delete(output, recursive: true);
    }
  }
}
