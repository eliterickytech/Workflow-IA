using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.RAG.Indexing;

/// <summary>
/// Curation of distilled memories (RIC-48): approve sets humanApproved=true; discard
/// soft-deletes (discarded=true). Accepts the collection aliases execution_memories,
/// solution_patterns and playbooks, with or without the rag_ prefix.
/// </summary>
public class MongoMemoryCurator : IRagMemoryCurator
{
  private static readonly Dictionary<string, string> CollectionAliases = new(StringComparer.OrdinalIgnoreCase)
  {
    ["execution_memories"] = "rag_execution_memories",
    ["rag_execution_memories"] = "rag_execution_memories"
  };

  private readonly IMongoDatabase _database;

  public MongoMemoryCurator(IMongoDatabase database) => _database = database;

  public bool IsSupportedCollection(string collection)
    => !string.IsNullOrWhiteSpace(collection) && CollectionAliases.ContainsKey(collection.Trim());

  public Task<bool> ApproveAsync(string collection, Guid id, CancellationToken ct = default)
    => UpdateAsync(
      collection,
      id,
      Builders<BsonDocument>.Update
        .Set("humanApproved", true)
        .Set("updatedAt", DateTime.UtcNow),
      ct);

  public Task<bool> DiscardAsync(string collection, Guid id, CancellationToken ct = default)
    => UpdateAsync(
      collection,
      id,
      Builders<BsonDocument>.Update
        .Set("discarded", true)
        .Set("updatedAt", DateTime.UtcNow),
      ct);

  public Task<bool> RestoreAsync(string collection, Guid id, CancellationToken ct = default)
    => UpdateAsync(
      collection,
      id,
      Builders<BsonDocument>.Update
        .Set("discarded", false)
        .Set("updatedAt", DateTime.UtcNow),
      ct);

  private async Task<bool> UpdateAsync(
    string collection,
    Guid id,
    UpdateDefinition<BsonDocument> update,
    CancellationToken ct)
  {
    if (!CollectionAliases.TryGetValue(collection.Trim(), out var collectionName))
      throw new ArgumentException($"Collection '{collection}' is not curatable.", nameof(collection));

    var target = _database.GetCollection<BsonDocument>(collectionName);
    var filter = Builders<BsonDocument>.Filter.Eq(
      "_id",
      new BsonBinaryData(id, GuidRepresentation.CSharpLegacy));

    var result = await target.UpdateOneAsync(filter, update, cancellationToken: ct);
    return result.MatchedCount > 0;
  }
}
