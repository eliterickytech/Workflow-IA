using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.MongoReview;

[Collection("mongo")]
public class MongoReviewDispatchMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task SeedsDevReviewTargetWithoutReplacingCredentialsOrCustomSkillAndIsRepeatable()
  {
    var projects = fixture.Reset<BsonDocument>("projects");
    var settings = fixture.Reset<BsonDocument>("project_settings");
    var skills = fixture.Reset<BsonDocument>("skills");
    fixture.Reset<BsonDocument>("tools");
    fixture.Reset<BsonDocument>("agents");
    fixture.Reset<BsonDocument>("mcp_servers");
    var id = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    await projects.InsertOneAsync(new BsonDocument { { "_id", id }, { "slug", "hr-peoplebudget" } });
    await settings.InsertOneAsync(new BsonDocument { { "projectId", id }, { "productDatabases", new BsonArray {
      new BsonDocument { { "environment", "dev" }, { "controlDatabase", "peoplebudget" }, { "connectionStringEncrypted", "fixture-preservada" } },
      new BsonDocument { { "environment", "prod" }, { "reviewTenant", "custom-prod" } } } } });
    await skills.InsertOneAsync(new BsonDocument { { "name", "mongo-query-reviewer" }, { "content", "Instrucao personalizada" } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M084_MongoReviewDispatchAndChecklist();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var environments = (await settings.Find(new BsonDocument("projectId", id)).FirstAsync())["productDatabases"].AsBsonArray;
    Assert.Equal("PeopleBudgetDEV", environments[0]["reviewTenant"].AsString);
    Assert.Equal("fixture-preservada", environments[0]["connectionStringEncrypted"].AsString);
    Assert.Equal("custom-prod", environments[1]["reviewTenant"].AsString);
    var content = (await skills.Find(new BsonDocument("name", "mongo-query-reviewer")).FirstAsync())["content"].AsString;
    Assert.StartsWith("Instrucao personalizada", content);
    Assert.Equal(1, content.Split("## Solicitacao e alvo da revisao MongoDB").Length - 1);
  }
}
