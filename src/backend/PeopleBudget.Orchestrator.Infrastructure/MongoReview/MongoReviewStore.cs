using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.Scoping;

namespace PeopleBudget.Orchestrator.Infrastructure.MongoReview;

/// <summary>Documentos BSON com os mesmos CSUUID e convencoes do restante do projeto.</summary>
public sealed class MongoReviewStore(IMongoDatabase database) : IMongoReviewStore
{
  private readonly IMongoCollection<BsonDocument> _reviews = database.GetCollection<BsonDocument>("mongo_reviews");
  private readonly IMongoCollection<BsonDocument> _captures = database.GetCollection<BsonDocument>("mongo_read_captures");
  private readonly IMongoCollection<BsonDocument> _runs = database.GetCollection<BsonDocument>("mongo_review_runs");

  private static BsonBinaryData Id(Guid value) => new(value, GuidRepresentation.CSharpLegacy);

  private static BsonDocument Document<T>(T record) where T : class
  {
    var document = record.ToBsonDocument();
    if (record is MongoReviewRecord review)
      document["ownerUserId"] = string.IsNullOrWhiteSpace(review.OwnerUserId) ? BsonNull.Value : Id(Guid.Parse(review.OwnerUserId));
    return document;
  }

  private static T? Read<T>(BsonDocument? doc) where T : class
  {
    if (doc is null) return null;
    if (typeof(T) == typeof(MongoReviewRecord))
    {
      doc = doc.DeepClone().AsBsonDocument;
      if (doc.GetValue("ownerUserId", BsonNull.Value) is BsonBinaryData owner)
        doc["ownerUserId"] = owner.ToGuid(GuidRepresentation.CSharpLegacy).ToString();
    }
    return BsonSerializer.Deserialize<T>(doc);
  }

  public Task InsertAsync(MongoReviewRecord review, CancellationToken ct)
    => _reviews.InsertOneAsync(Document(review), cancellationToken: ct);

  public Task ReplaceAsync(MongoReviewRecord review, CancellationToken ct)
    => _reviews.ReplaceOneAsync(new BsonDocument("_id", Id(review.Id)), Document(review), cancellationToken: ct);

  public async Task<MongoReviewRecord?> GetAsync(Guid id, CancellationToken ct)
    => Read<MongoReviewRecord>(await _reviews.Find(new BsonDocument("_id", Id(id))).FirstOrDefaultAsync(ct));

  public async Task<IReadOnlyList<MongoReviewRecord>> ForExecutionAsync(Guid executionId, CancellationToken ct)
    => (await _reviews.Find(new BsonDocument("executionId", Id(executionId)))
      .Sort(new BsonDocument("createdAt", -1)).ToListAsync(ct)).Select(d => Read<MongoReviewRecord>(d)!).ToList();

  public async Task<IReadOnlyList<MongoReviewRecord>> ForActivityAsync(Guid projectId, Guid activityId, CancellationToken ct)
    => (await _reviews.Find(new BsonDocument { { "projectId", Id(projectId) }, { "activityId", Id(activityId) } })
      .Sort(new BsonDocument("createdAt", -1)).Limit(200).ToListAsync(ct)).Select(d => Read<MongoReviewRecord>(d)!).ToList();

  public async Task<IReadOnlyList<MongoReviewRecord>> ListAsync(ProjectScope scope,
    IReadOnlyCollection<Guid>? activities, string? owner, DateTime from, DateTime to, int limit, CancellationToken ct)
  {
    var f = Builders<BsonDocument>.Filter;
    var filter = f.Gte("createdAt", from) & f.Lte("createdAt", to);
    if (!scope.AllProjects) filter &= f.In("projectId", scope.ProjectIds.Select(Id));
    if (activities is not null) filter &= f.In("activityId", activities.Select(Id));
    if (owner is not null) filter &= f.Eq("ownerUserId", Id(Guid.Parse(owner)));
    return (await _reviews.Find(filter).Sort(new BsonDocument("createdAt", -1)).Limit(limit).ToListAsync(ct))
      .Select(d => Read<MongoReviewRecord>(d)!).ToList();
  }

  public Task InsertCaptureAsync(MongoReadCapture capture, CancellationToken ct)
    => _captures.InsertOneAsync(Document(capture), cancellationToken: ct);

  public async Task<MongoReadCapture?> GetCaptureAsync(Guid id, CancellationToken ct)
  {
    var doc = await _captures.Find(new BsonDocument("_id", Id(id))).FirstOrDefaultAsync(ct);
    return Read<MongoReadCapture>(doc);
  }

  public Task SaveInvocationAsync(MongoSpecialistInvocation run, CancellationToken ct)
    => _runs.ReplaceOneAsync(new BsonDocument("_id", Id(run.Id)), Document(run), new ReplaceOptions { IsUpsert = true }, ct);

  public async Task<MongoSpecialistInvocation?> GetInvocationAsync(Guid id, CancellationToken ct)
  {
    var doc = await _runs.Find(new BsonDocument("_id", Id(id))).FirstOrDefaultAsync(ct);
    return Read<MongoSpecialistInvocation>(doc);
  }
}
