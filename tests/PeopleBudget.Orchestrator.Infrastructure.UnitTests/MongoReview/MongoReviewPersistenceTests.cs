using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Infrastructure.MongoReview;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.MongoReview;

[Collection("mongo")]
public class MongoReviewPersistenceTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("mongo_review_" + Guid.NewGuid().ToString("N"));

  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  [Fact]
  public async Task MigrationIsIdempotentAndProducesReadableAgentAndSkillWithAttachments()
  {
    var agents = _database.GetCollection<Agent>("agents");
    await agents.InsertOneAsync(Agent.Create("ExpertDeveloper", "Backend", Guid.NewGuid()));
    await agents.InsertOneAsync(Agent.Create("DevopsEngineer", "Devops", Guid.NewGuid()));
    var servers = _database.GetCollection<McpServer>("mcp_servers");
    await servers.InsertOneAsync(McpServer.Create("orchestrator", "stdio", "{ORCHESTRATOR_NATIVE}"));
    await servers.InsertOneAsync(McpServer.Create("mongodb-dev", "stdio", "{ORCHESTRATOR_NATIVE}"));
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    var migration = new M055_MongoDbSpecialistAndEfficiency();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var specialist = Assert.Single(await agents.Find(a => a.Name == "MongoDbSpecialist").ToListAsync());
    Assert.Null(specialist.PromptFormId);
    Assert.Null(specialist.PromptFormIdWhenRefined);
    Assert.Null(specialist.SubProjectScope);
    Assert.Equal(14, specialist.Tools.Count);
    Assert.Empty(specialist.SubAgentIds);
    var backend = await agents.Find(a => a.Name == "ExpertDeveloper").SingleAsync();
    Assert.Equal(specialist.Id, Assert.Single(backend.SubAgentIds));
    var skill = await _database.GetCollection<Skill>("skills").Find(s => s.Name == "mongo-query-reviewer").SingleAsync();
    Assert.Contains("mongo_review_begin", skill.Content);
    Assert.Equal(25, skill.Attachments.Count);
    Assert.Contains(skill.Attachments, a => a.Path == "knowledge/index.md");
    Assert.Contains(skill.Attachments, a => a.Path == "references/driver-evidence.md");
    var server = await servers.Find(s => s.Name == "mongodb-dev").SingleAsync();
    Assert.Single(server.Tools, t => t.Name == "product_db_explain_query");
  }

  [Fact]
  public async Task M075RewritesTheReviewerSkillWithProblemAndRationaleOnce()
  {
    var skills = _database.GetCollection<BsonDocument>("skills");
    await skills.InsertOneAsync(new BsonDocument { { "_id", Guid.NewGuid().ToString() }, { "name", M075_MongoReviewSuggestionFields.Skill }, { "content", "antigo" } });
    await skills.InsertOneAsync(new BsonDocument { { "_id", Guid.NewGuid().ToString() }, { "name", "outra" }, { "content", "antigo" } });
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await new M075_MongoReviewSuggestionFields().UpAsync(context);
    var first = await skills.Find(new BsonDocument("name", M075_MongoReviewSuggestionFields.Skill)).SingleAsync();
    await new M075_MongoReviewSuggestionFields().UpAsync(context);
    var second = await skills.Find(new BsonDocument("name", M075_MongoReviewSuggestionFields.Skill)).SingleAsync();
    Assert.Equal(first, second);
    var content = second["content"].AsString;
    Assert.Contains("problem: o que esta ruim", content);
    Assert.Contains("rationale: por que fazer", content);
    Assert.Equal("antigo", (await skills.Find(new BsonDocument("name", "outra")).SingleAsync())["content"].AsString);
  }

  [Fact]
  public async Task StoreRoundTripsHistoryAndFiltersProjectOwnerAndActivity()
  {
    var store = new MongoReviewStore(_database);
    var project = Guid.NewGuid();
    var activity = Guid.NewGuid();
    var now = DateTime.UtcNow;
    var owner = Guid.NewGuid().ToString();
    var review = new MongoReviewRecord(Guid.NewGuid(), project, activity, Guid.NewGuid(), "RIC-282", "hr-management", owner, now, "pending");
    await store.InsertAsync(review, default);
    await store.InsertAsync(review with { Id = Guid.NewGuid(), ProjectId = Guid.NewGuid() }, default);
    await store.InsertAsync(review with { Id = Guid.NewGuid(), OwnerUserId = Guid.NewGuid().ToString() }, default);
    var items = await store.ListAsync(ProjectScope.Of([project]), [activity], owner, now.AddDays(-1), now.AddDays(1), 100, default);
    Assert.Equal(review.Id, Assert.Single(items).Id);
    await store.ReplaceAsync(review with { Status = "no-impact", SpecialistInvoked = true }, default);
    Assert.True((await store.GetAsync(review.Id, default))!.SpecialistInvoked);
    Assert.Empty(await store.ListAsync(ProjectScope.None, null, null, now.AddDays(-1), now.AddDays(1), 100, default));
    Assert.Equal(2, (await store.ForActivityAsync(project, activity, default)).Count);
    Assert.Empty(await store.ForActivityAsync(Guid.NewGuid(), activity, default));
    var run = new MongoSpecialistInvocation(Guid.NewGuid(), review.ExecutionId, now);
    await store.SaveInvocationAsync(run, default);
    await store.SaveInvocationAsync(run with { Success = true }, default);
    Assert.True((await store.GetInvocationAsync(run.Id, default))!.Success);
  }

  [Fact]
  public async Task CaptureAndComparisonRoundTripExplainWorkAndProductionExtensionPoint()
  {
    var store = new MongoReviewStore(_database);
    var now = DateTime.UtcNow;
    var capture = new MongoReadCapture(Guid.NewGuid(), Guid.NewGuid(), "employee-active", "dev", "tenant-test", "Employee",
      "ativos", "{}", now, [10, 11, 12, 10, 11, 12, 10], 11, "digest", 20, 1000, true,
      Work: new MongoExplainWork(10000, 0, 20, "COLLSCAN", null));
    await store.InsertCaptureAsync(capture, default);
    var read = await store.GetCaptureAsync(capture.Id, default);
    Assert.Equal(capture.Work, read!.Work);

    var work = new MongoWorkComparison(true, "ok", 10000, 20, 99.8, 0, 20, null, "COLLSCAN", "IXSCAN", null, "ix_active");
    var review = new MongoReviewRecord(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "RIC-282", "hr-management",
      Guid.NewGuid().ToString(), now, "completed", SpecialistInvoked: true, Queries:
      [new MongoQueryReview("employee-active", "Employee", "{}", "s", "r", "applied", capture.Id, Guid.NewGuid(),
        new MongoReviewComparison(false, "ruido", 11, 10, null, Work: work))]);
    await store.InsertAsync(review, default);

    await store.InsertAsync(review with { Id = Guid.NewGuid(), Queries = [review.Queries![0] with { Problem = "COLLSCAN", Rationale = "menos docs" }] }, default);
    var withText = (await store.ForExecutionAsync(review.ExecutionId, default)).Single(r => r.Id != review.Id);
    Assert.Equal(("COLLSCAN", "menos docs"), (withText.Queries![0].Problem, withText.Queries[0].Rationale));
    Assert.True(withText.HasSuggestion);

    var comparison = Assert.Single((await store.GetAsync(review.Id, default))!.Queries!).Comparison!;
    Assert.Equal(work, comparison.Work);
    Assert.True(comparison.Work!.Proven);
    Assert.Null(comparison.ProductionGain);
  }
}
