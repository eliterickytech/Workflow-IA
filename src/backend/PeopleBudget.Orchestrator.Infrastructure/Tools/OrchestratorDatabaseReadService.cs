using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.Infrastructure.Tools;

public class OrchestratorDatabaseReadService : IOrchestratorDatabaseReadService
{
  private static readonly HashSet<string> RestrictedCollections = new(StringComparer.OrdinalIgnoreCase)
  {
    "users",
    "api_keys",
    "secrets"
  };

  private readonly IMongoDatabase _database;

  public OrchestratorDatabaseReadService(IMongoDatabase database)
  {
    _database = database;
  }

  public async Task<IReadOnlyList<string>> ListCollectionsAsync(CancellationToken ct = default)
  {
    var collections = await _database.ListCollectionNames().ToListAsync(ct);
    return collections
      .Where(collection => !RestrictedCollections.Contains(collection))
      .OrderBy(collection => collection)
      .ToList();
  }

  public async Task<OrchestratorDatabaseFindResult> FindAsync(
    string collection,
    string? filterJson = null,
    string? projectionJson = null,
    int? limit = null,
    CancellationToken ct = default)
  {
    EnsureAllowed(collection);

    var mongoCollection = _database.GetCollection<BsonDocument>(collection);
    var filter = string.IsNullOrWhiteSpace(filterJson)
      ? FilterDefinition<BsonDocument>.Empty
      : new BsonDocumentFilterDefinition<BsonDocument>(BsonDocument.Parse(filterJson));

    var find = mongoCollection.Find(filter).Limit(Math.Clamp(limit ?? 20, 1, 100));

    if (!string.IsNullOrWhiteSpace(projectionJson))
      find = find.Project<BsonDocument>(BsonDocument.Parse(projectionJson));

    var documents = await find.ToListAsync(ct);

    return new OrchestratorDatabaseFindResult(
      collection,
      documents.Select(doc => doc.ToJson()).ToList());
  }

  public async Task<long> CountAsync(
    string collection,
    string? filterJson = null,
    CancellationToken ct = default)
  {
    EnsureAllowed(collection);

    var mongoCollection = _database.GetCollection<BsonDocument>(collection);
    var filter = string.IsNullOrWhiteSpace(filterJson)
      ? FilterDefinition<BsonDocument>.Empty
      : new BsonDocumentFilterDefinition<BsonDocument>(BsonDocument.Parse(filterJson));

    return await mongoCollection.CountDocumentsAsync(filter, cancellationToken: ct);
  }

  private static void EnsureAllowed(string collection)
  {
    if (string.IsNullOrWhiteSpace(collection))
      throw new InvalidOperationException("Collection name is required.");

    if (RestrictedCollections.Contains(collection))
      throw new InvalidOperationException($"Collection '{collection}' is restricted.");
  }
}
