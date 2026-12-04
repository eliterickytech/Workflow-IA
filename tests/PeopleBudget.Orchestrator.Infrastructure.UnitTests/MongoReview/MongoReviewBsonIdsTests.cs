using System.Text.Json;
using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Infrastructure.MongoReview;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.MongoReview;

[Collection("mongo")]
public sealed class MongoReviewBsonIdsTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _db = fixture.Database.Client.GetDatabase("mongo_review_ids_" + Guid.NewGuid().ToString("N"));
  private readonly string _backup = Path.Combine(Path.GetTempPath(), "orchestrator-review-backup-" + Guid.NewGuid().ToString("N"));
  private IMongoMigrationContext Context => new MongoMigrationContext(_db, new ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string, string?> { ["Migrations:BackupDirectory"] = _backup }).Build());

  public void Dispose()
  {
    _db.Client.DropDatabase(_db.DatabaseNamespace.DatabaseName);
    if (Directory.Exists(_backup)) Directory.Delete(_backup, true);
  }

  private static MongoReviewRecord Review() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
    "DRHOPERACAO-919", "hr-peoplebudget-worker-product", Guid.NewGuid().ToString(), DateTime.UtcNow.Date, "completed",
    Summary: "Parecer preservado", SpecialistInvoked: true, SpecialistRunId: Guid.NewGuid(), Queries:
    [new("consulta", "SalaryMass", "{}", "resumo", "usar indice", "applied", Guid.NewGuid(), Guid.NewGuid())]);

  private IMongoCollection<BsonDocument> Collection(string name) => _db.GetCollection<BsonDocument>(name);
  private static BsonBinaryData Id(Guid id) => new(id, GuidRepresentation.CSharpLegacy);
  private static void AssertId(BsonValue value, Guid expected)
  {
    Assert.Equal(BsonType.Binary, value.BsonType);
    Assert.Equal(BsonBinarySubType.UuidLegacy, value.AsBsonBinaryData.SubType);
    Assert.Equal(expected, value.AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy));
  }

  [Fact]
  public async Task NewWritesUseNativeBsonAndCsuuidIncludingNestedReferences()
  {
    var store = new MongoReviewStore(_db);
    var review = Review();
    await store.InsertAsync(review, default);
    var doc = await Collection("mongo_reviews").Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    Assert.False(doc.Contains("payload"));
    AssertId(doc["_id"], review.Id);
    AssertId(doc["projectId"], review.ProjectId);
    AssertId(doc["activityId"], review.ActivityId);
    AssertId(doc["executionId"], review.ExecutionId);
    AssertId(doc["ownerUserId"], Guid.Parse(review.OwnerUserId));
    AssertId(doc["specialistRunId"], review.SpecialistRunId!.Value);
    AssertId(doc["queries"][0]["beforeCaptureId"], review.Queries![0].BeforeCaptureId!.Value);
    AssertId(doc["queries"][0]["afterCaptureId"], review.Queries[0].AfterCaptureId!.Value);
    Assert.Equal(BsonType.DateTime, doc["createdAt"].BsonType);
    Assert.Equal(review.OwnerUserId, (await store.GetAsync(review.Id, default))!.OwnerUserId);

    var capture = new MongoReadCapture(review.Queries[0].BeforeCaptureId!.Value, review.Id, "consulta", "dev", "base",
      "SalaryMass", "baseline", "{}", review.CreatedAt, [10, 11], 10.5, "hash", 20, 100, true,
      Work: new(100, 10, 20, "IXSCAN", "indice"));
    await store.InsertCaptureAsync(capture, default);
    var savedCapture = await Collection("mongo_read_captures").Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    Assert.False(savedCapture.Contains("payload"));
    AssertId(savedCapture["_id"], capture.Id);
    AssertId(savedCapture["reviewId"], review.Id);
    Assert.Equal(capture.Work, (await store.GetCaptureAsync(capture.Id, default))!.Work);

    var run = new MongoSpecialistInvocation(review.SpecialistRunId.Value, review.ExecutionId, review.CreatedAt);
    await store.SaveInvocationAsync(run, default);
    await store.SaveInvocationAsync(run with { Success = true }, default);
    var savedRun = await Collection("mongo_review_runs").Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    Assert.False(savedRun.Contains("payload"));
    AssertId(savedRun["_id"], run.Id);
    AssertId(savedRun["executionId"], run.ExecutionId);
    Assert.True((await store.GetInvocationAsync(run.Id, default))!.Success);
  }

  [Fact]
  public async Task MigrationPreservesLegacyEvidenceReferencesAndVerifiedBackupAndCanBeRepeated()
  {
    var review = Review();
    var capture = new MongoReadCapture(review.Queries![0].BeforeCaptureId!.Value, review.Id, "consulta", "dev", "base",
      "SalaryMass", "baseline", "{}", review.CreatedAt, [10, 11], 10.5, "hash", 20, 100, true);
    var run = new MongoSpecialistInvocation(review.SpecialistRunId!.Value, review.ExecutionId, review.CreatedAt, true);
    await Collection("mongo_reviews").InsertOneAsync(new BsonDocument {
      { "_id", review.Id.ToString() }, { "projectId", review.ProjectId.ToString() },
      { "executionId", review.ExecutionId.ToString() }, { "payload", JsonSerializer.Serialize(review) } });
    await Collection("mongo_read_captures").InsertOneAsync(new BsonDocument {
      { "_id", capture.Id.ToString() }, { "reviewId", review.Id.ToString() }, { "payload", JsonSerializer.Serialize(capture) } });
    await Collection("mongo_review_runs").InsertOneAsync(new BsonDocument {
      { "_id", run.Id.ToString() }, { "payload", JsonSerializer.Serialize(run) } });
    var migration = new M090_MongoReviewBsonIds();
    await migration.UpAsync(Context);
    await migration.UpAsync(Context);
    var store = new MongoReviewStore(_db);
    var saved = await store.GetAsync(review.Id, default);
    Assert.NotNull(saved);
    Assert.Equal(review.Summary, saved.Summary);
    Assert.Equal(review.Queries[0], Assert.Single(saved.Queries!));
    Assert.Single(await store.ForExecutionAsync(review.ExecutionId, default));
    Assert.Single(await store.ForActivityAsync(review.ProjectId, review.ActivityId, default));
    Assert.Equal(capture.SamplesMs, (await store.GetCaptureAsync(capture.Id, default))!.SamplesMs);
    Assert.Equal(run, await store.GetInvocationAsync(run.Id, default));
    Assert.Single(Directory.GetDirectories(_backup));
    var backupFile = Directory.GetFiles(_backup, "mongo_reviews.jsonl", SearchOption.AllDirectories).Single();
    Assert.Contains("payload", await File.ReadAllTextAsync(backupFile));
    foreach (var name in new[] { "mongo_reviews", "mongo_read_captures", "mongo_review_runs" })
    {
      var doc = await Collection(name).Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
      Assert.Equal(BsonBinarySubType.UuidLegacy, doc["_id"].AsBsonBinaryData.SubType);
      Assert.False(doc.Contains("payload"));
    }
  }

  [Fact]
  public async Task ConflictingLogicalIdsAbortBeforeAnyCollectionIsChanged()
  {
    var review = Review();
    await new MongoReviewStore(_db).InsertAsync(review, default);
    var original = new BsonDocument { { "_id", review.Id.ToString() },
      { "payload", JsonSerializer.Serialize(review with { Summary = "conteudo diferente" }) } };
    await Collection("mongo_reviews").InsertOneAsync(original);
    await Assert.ThrowsAsync<InvalidOperationException>(() => new M090_MongoReviewBsonIds().UpAsync(Context));
    Assert.Equal(2, await Collection("mongo_reviews").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    Assert.Equal(original, await Collection("mongo_reviews").Find(new BsonDocument("_id", review.Id.ToString())).SingleAsync());
    Assert.False(Directory.Exists(_backup));
  }

  [Fact]
  public void ConversionPreservesStandardUuidMeaningAndRejectsDivergentReferences()
  {
    var id = Guid.NewGuid();
    var doc = M090_MongoReviewBsonIds.ConvertDocument(new BsonDocument {
      { "_id", new BsonBinaryData(id, GuidRepresentation.Standard) }, { "executionId", Id(Guid.NewGuid()) } });
    AssertId(doc["_id"], id);
    Assert.Throws<FormatException>(() => M090_MongoReviewBsonIds.ConvertDocument(new BsonDocument {
      { "_id", Guid.NewGuid().ToString() }, { "payload", JsonSerializer.Serialize(Review()) } }));
  }
}
