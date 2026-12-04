using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.RAG.Persistence;

/// <summary>
/// Le <c>rag_execution_memories</c> para a tela de Memorias de Execucao, juntando cada memoria a
/// execucao de origem em <c>executions</c>. O escopo por projeto e resolvido pela execucao: o
/// documento da memoria so guarda o nome normalizado do projeto, que nao serve de chave.
///
/// <para>Com escopo restrito, a consulta parte das execucoes do projeto e busca as memorias
/// delas; sem corte, parte das memorias mais recentes. Nos dois casos o vetor de embedding fica
/// de fora da projecao: sao 1024 floats por documento que a tela nao usa.</para>
/// </summary>
public class MongoExecutionMemoryReader : IExecutionMemoryReader
{
  private const string MemoriesCollection = "rag_execution_memories";
  private const string ExecutionsCollection = "executions";

  private readonly IMongoCollection<ExecutionMemoryDocument> _memories;
  private readonly IMongoCollection<WorkflowExecution> _executions;

  public MongoExecutionMemoryReader(IMongoDatabase database)
  {
    _memories = database.GetCollection<ExecutionMemoryDocument>(MemoriesCollection);
    _executions = database.GetCollection<WorkflowExecution>(ExecutionsCollection);
  }

  public async Task<IReadOnlyList<ExecutionMemoryRecord>> ListAsync(
    ProjectScope scope, int limit, CancellationToken ct = default)
  {
    if (scope.IsEmpty)
      return Array.Empty<ExecutionMemoryRecord>();

    var take = Math.Clamp(limit, 1, 2000);
    List<ExecutionMemoryDocument> documents;
    Dictionary<Guid, ExecutionInfo> executions;

    if (scope.AllProjects)
    {
      documents = await FindMemoriesAsync(FilterDefinition<ExecutionMemoryDocument>.Empty, take, ct);
      executions = await LoadExecutionsAsync(
        Builders<WorkflowExecution>.Filter.In(e => e.Id, documents.Select(d => d.ExecutionId).Distinct()),
        ct);
    }
    else
    {
      executions = await LoadExecutionsAsync(
        Builders<WorkflowExecution>.Filter.In(e => e.ProjectId, scope.ProjectIds.Select(p => (Guid?)p)),
        ct);
      if (executions.Count == 0)
        return Array.Empty<ExecutionMemoryRecord>();

      documents = await FindMemoriesAsync(
        Builders<ExecutionMemoryDocument>.Filter.In(m => m.ExecutionId, executions.Keys),
        take,
        ct);
    }

    return documents
      .Select(d => ToRecord(d, executions.GetValueOrDefault(d.ExecutionId)))
      .ToList();
  }

  public async Task<ExecutionMemoryRecord?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    var document = await _memories
      .Find(Builders<ExecutionMemoryDocument>.Filter.Eq(m => m.Id, id))
      .Project<ExecutionMemoryDocument>(WithoutEmbedding())
      .FirstOrDefaultAsync(ct);
    if (document is null)
      return null;

    var executions = await LoadExecutionsAsync(
      Builders<WorkflowExecution>.Filter.Eq(e => e.Id, document.ExecutionId), ct);
    return ToRecord(document, executions.GetValueOrDefault(document.ExecutionId));
  }

  private Task<List<ExecutionMemoryDocument>> FindMemoriesAsync(
    FilterDefinition<ExecutionMemoryDocument> filter, int take, CancellationToken ct)
    => _memories
      .Find(filter)
      .SortByDescending(m => m.CreatedAt)
      .Limit(take)
      .Project<ExecutionMemoryDocument>(WithoutEmbedding())
      .ToListAsync(ct);

  private static ProjectionDefinition<ExecutionMemoryDocument> WithoutEmbedding()
    => Builders<ExecutionMemoryDocument>.Projection.Exclude(m => m.Embedding);

  private async Task<Dictionary<Guid, ExecutionInfo>> LoadExecutionsAsync(
    FilterDefinition<WorkflowExecution> filter, CancellationToken ct)
  {
    var rows = await _executions
      .Find(filter)
      .Project(Builders<WorkflowExecution>.Projection
        .Include(e => e.ProjectId)
        .Include(e => e.ProjectName)
        .Include(e => e.ActivityId)
        .Include(e => e.ActivityName)
        .Include(e => e.WorkflowName))
      .ToListAsync(ct);

    var result = new Dictionary<Guid, ExecutionInfo>();
    foreach (var row in rows)
    {
      if (ReadGuid(row, "_id") is not { } executionId)
        continue;

      result[executionId] = new ExecutionInfo(
        ReadGuid(row, "projectId"),
        ReadString(row, "projectName"),
        ReadGuid(row, "activityId"),
        ReadString(row, "activityName"),
        ReadString(row, "workflowName"));
    }

    return result;
  }

  private static ExecutionMemoryRecord ToRecord(ExecutionMemoryDocument d, ExecutionInfo? execution) => new()
  {
    Id = d.Id,
    ExecutionId = d.ExecutionId,
    WorkflowId = d.WorkflowId,
    Title = d.Title ?? string.Empty,
    Content = d.Content ?? string.Empty,
    Activity = d.Activity ?? string.Empty,
    Status = d.Status ?? string.Empty,
    Agents = d.Agents ?? new List<string>(),
    ChangedFiles = d.ChangedFiles ?? new List<string>(),
    ModuleScope = d.ModuleScope ?? new List<string>(),
    BuildSucceeded = d.BuildSucceeded,
    TestsSucceeded = d.TestsSucceeded,
    ApprovalFeedback = d.ApprovalFeedback,
    FailureReason = d.FailureReason,
    Confidence = d.Confidence,
    HumanApproved = d.HumanApproved,
    Discarded = d.Discarded,
    CreatedAt = d.CreatedAt,
    UpdatedAt = d.UpdatedAt,
    FreshUntil = d.FreshUntil,
    ProjectId = execution?.ProjectId,
    ProjectName = execution?.ProjectName,
    ActivityId = execution?.ActivityId,
    ActivityName = execution?.ActivityName,
    WorkflowName = execution?.WorkflowName
  };

  /// <summary>Guid gravado como binario (legado C# ou padrao) ou como texto.</summary>
  private static Guid? ReadGuid(BsonDocument row, string field)
  {
    if (!row.TryGetValue(field, out var value) || value.IsBsonNull)
      return null;

    if (value is BsonBinaryData binary)
    {
      if (binary.SubType == BsonBinarySubType.UuidLegacy)
        return binary.ToGuid(GuidRepresentation.CSharpLegacy);
      if (binary.SubType == BsonBinarySubType.UuidStandard)
        return binary.ToGuid(GuidRepresentation.Standard);
      return null;
    }

    return value.IsString && Guid.TryParse(value.AsString, out var parsed) ? parsed : null;
  }

  private static string? ReadString(BsonDocument row, string field)
    => row.TryGetValue(field, out var value) && value.IsString && !string.IsNullOrWhiteSpace(value.AsString)
      ? value.AsString
      : null;

  private sealed record ExecutionInfo(
    Guid? ProjectId,
    string? ProjectName,
    Guid? ActivityId,
    string? ActivityName,
    string? WorkflowName);
}
