using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.MongoReview;

[Collection("mongo")]
public class MongoReviewApplicabilityMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("mongo_scope_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task RemovesMandatoryNoImpactReviewPreservesCustomizationAndIsIdempotent()
  {
    var agents = _database.GetCollection<BsonDocument>("agents");
    await agents.InsertOneAsync(new BsonDocument { { "_id", "backend" }, { "name", "ExpertDeveloper" }, { "projectId", "custom" },
      { "instructions", new BsonArray {
        new BsonDocument { { "category", "mongo-review" }, { "content", "CUSTOMIZACAO\nRevisao MongoDB e obrigatoria em TODA atividade Backend antes de qualquer commit.\nMesmo sem impacto MongoDB, a chamada e obrigatoria e registra no-impact, sem ganho artificial de zero." } },
        new BsonDocument { { "category", "other" }, { "content", "Outra regra de MongoDB preservada." } }
      } } });
    var skills = _database.GetCollection<BsonDocument>("skills");
    await skills.InsertOneAsync(new BsonDocument { { "_id", "git" }, { "name", "git-pr-open" },
      { "content", "CUSTOMIZACAO\nEntrega Backend exige tambem mongo_review_check para cada repositorio, depois de preparar o index Git." } });
    var migration = new M089_MongoReviewApplicability();
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    var first = await agents.Find(new BsonDocument("_id", "backend")).SingleAsync();
    var firstSkill = await skills.Find(new BsonDocument("_id", "git")).SingleAsync();
    Assert.Equal("custom", first["projectId"].AsString);
    Assert.Contains("CUSTOMIZACAO", first.ToJson());
    var instructions = first["instructions"].AsBsonArray.Select(i => i["content"].AsString).ToList();
    Assert.Single(instructions.Where(c => c.Contains(MongoReviewApplicabilityPolicy.Instruction, StringComparison.Ordinal)));
    Assert.DoesNotContain("TODA atividade Backend", string.Join("\n", instructions));
    Assert.Equal("Outra regra de MongoDB preservada.", instructions[1]);
    Assert.Contains("CUSTOMIZACAO", firstSkill["content"].AsString);
    Assert.Contains("Quando o diff alterar", firstSkill["content"].AsString);
    await migration.UpAsync(context);
    Assert.Equal(first, await agents.Find(new BsonDocument("_id", "backend")).SingleAsync());
    Assert.Equal(firstSkill, await skills.Find(new BsonDocument("_id", "git")).SingleAsync());
  }

  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
}
