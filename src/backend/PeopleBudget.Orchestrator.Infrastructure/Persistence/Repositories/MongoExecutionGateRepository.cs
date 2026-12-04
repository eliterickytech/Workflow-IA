using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoExecutionGateRepository : IExecutionGateRepository
{
  private readonly IMongoCollection<ExecutionGate> _collection;
  private readonly IMongoCollection<BsonDocument> _raw;

  public MongoExecutionGateRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<ExecutionGate>("execution_gates");
    _raw = database.GetCollection<BsonDocument>("execution_gates");
  }

  private static BsonBinaryData AsCSUUID(Guid id) =>
    new BsonBinaryData(id, GuidRepresentation.CSharpLegacy);

  public async Task<ExecutionGate?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    var filter = new BsonDocument("_id", AsCSUUID(id));
    var doc = await _raw.Find(filter).FirstOrDefaultAsync(ct);
    return doc == null ? null : MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ExecutionGate>(doc);
  }

  public async Task<ExecutionGate?> GetActiveAsync(Guid executionId, string gateName, CancellationToken ct = default)
  {
    var filter = new BsonDocument
    {
      { "executionId", AsCSUUID(executionId) },
      { "gateName", gateName.Trim() },
      { "status", EGateStatus.Pending.ToString() },
    };
    var doc = await _raw.Find(filter).FirstOrDefaultAsync(ct);
    return doc == null ? null : MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ExecutionGate>(doc);
  }

  public async Task<IReadOnlyList<ExecutionGate>> ListByExecutionAsync(Guid executionId, CancellationToken ct = default)
  {
    var filter = new BsonDocument("executionId", AsCSUUID(executionId));
    var docs = await _raw.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending("requestedAt")).ToListAsync(ct);
    return docs.Select(d => MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ExecutionGate>(d)).ToList();
  }

  public async Task<IReadOnlyList<ExecutionGate>> ListByActivityAsync(Guid activityId, CancellationToken ct = default)
  {
    var filter = new BsonDocument("activityId", AsCSUUID(activityId));
    var docs = await _raw.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending("requestedAt")).ToListAsync(ct);
    return docs.Select(d => MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ExecutionGate>(d)).ToList();
  }

  public async Task<IReadOnlyList<ExecutionGate>> ListPendingAsync(CancellationToken ct = default)
  {
    var filter = new BsonDocument("status", EGateStatus.Pending.ToString());
    var docs = await _raw.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending("requestedAt")).ToListAsync(ct);
    return docs.Select(d => MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ExecutionGate>(d)).ToList();
  }

  public Task AddAsync(ExecutionGate gate, CancellationToken ct = default) =>
    _collection.InsertOneAsync(gate, cancellationToken: ct);

  public Task UpdateAsync(ExecutionGate gate, CancellationToken ct = default) =>
    _collection.ReplaceOneAsync(g => g.Id == gate.Id, gate, cancellationToken: ct);
}
