using System.Text.Json;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.Infrastructure.Approval;

/// <summary>
/// <see cref="IApprovalStore"/> duravel na colecao <c>approval_requests</c>. Persiste a solicitacao
/// (pendente) e a decisao (embutida), para que uma aprovacao pendente sobreviva a restart e possa ser
/// re-hidratada na UI. A coordenacao do waiter continua em memoria (<see cref="IApprovalWaiterRegistry"/>).
/// </summary>
public sealed class MongoApprovalStore : IApprovalStore
{
  private const string CollectionName = "approval_requests";

  private readonly IMongoCollection<ApprovalDocument> _collection;

  public MongoApprovalStore(IMongoDatabase database)
  {
    _collection = database.GetCollection<ApprovalDocument>(CollectionName);
  }

  /// <inheritdoc />
  public async Task SaveAsync(ApprovalRequest request, CancellationToken ct)
  {
    var document = ToDocument(request);
    await _collection.ReplaceOneAsync(
      doc => doc.Id == request.RequestId,
      document,
      new ReplaceOptions { IsUpsert = true },
      ct);
  }

  /// <inheritdoc />
  public async Task<ApprovalRequest?> GetAsync(Guid requestId, CancellationToken ct)
  {
    var document = await _collection.Find(doc => doc.Id == requestId).FirstOrDefaultAsync(ct);
    return document is null ? null : ToRequest(document);
  }

  /// <inheritdoc />
  public async Task ResolveAsync(ApprovalDecision decision, CancellationToken ct)
  {
    var update = Builders<ApprovalDocument>.Update
      .Set(doc => doc.Resolved, true)
      .Set(doc => doc.DecisionKind, decision.Decision)
      .Set(doc => doc.DecisionReason, decision.Reason)
      .Set(doc => doc.ModifiedInputJson, Serialize(decision.ModifiedInput))
      .Set(doc => doc.DecidedBy, decision.DecidedBy)
      .Set(doc => doc.DecidedAt, decision.DecidedAt)
      .SetOnInsert(doc => doc.CreatedAt, decision.DecidedAt);

    await _collection.UpdateOneAsync(
      doc => doc.Id == decision.RequestId,
      update,
      new UpdateOptions { IsUpsert = true },
      ct);
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<ApprovalRequest>> ListPendingAsync(CancellationToken ct)
  {
    var documents = await _collection.Find(doc => !doc.Resolved).ToListAsync(ct);
    return documents.Select(ToRequest).ToList();
  }

  private static ApprovalDocument ToDocument(ApprovalRequest request)
    => new()
    {
      Id = request.RequestId,
      Level = request.Level,
      Route = request.Route,
      CliTool = request.CliTool,
      WorkflowName = request.WorkflowName,
      StepOrder = request.StepOrder,
      AgentName = request.AgentName,
      ActivityId = request.ActivityId,
      ExecutionId = request.ExecutionId,
      SessionId = request.SessionId,
      Cwd = request.Cwd,
      ToolName = request.ToolName,
      ToolInputJson = Serialize(request.ToolInput),
      StepContext = request.StepContext,
      Resolved = false,
      CreatedAt = DateTime.UtcNow
    };

  private static ApprovalRequest ToRequest(ApprovalDocument document)
    => new(
      document.Id,
      document.Level,
      document.Route,
      document.CliTool,
      document.WorkflowName,
      document.StepOrder,
      document.AgentName,
      document.ActivityId,
      document.ExecutionId,
      document.SessionId,
      document.Cwd,
      document.ToolName,
      Deserialize(document.ToolInputJson),
      document.StepContext);

  private static string? Serialize(IReadOnlyDictionary<string, object?>? value)
    => value is null ? null : JsonSerializer.Serialize(value);

  private static IReadOnlyDictionary<string, object?>? Deserialize(string? json)
    => string.IsNullOrWhiteSpace(json)
      ? null
      : JsonSerializer.Deserialize<Dictionary<string, object?>>(json);
}
