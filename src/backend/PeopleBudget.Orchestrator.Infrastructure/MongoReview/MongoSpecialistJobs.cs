using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.MongoReview;

public sealed class MongoSpecialistJobs(IMongoDatabase database, IMongoReviewService reviews,
  IWorkflowExecutionRepository executions) : IMongoSpecialistJobs
{
  private readonly IMongoCollection<BsonDocument> _jobs = database.GetCollection<BsonDocument>("mongo_specialist_jobs");
  private static string Machine => Environment.MachineName.ToUpperInvariant();
  private static string Account => $"{Environment.UserDomainName}\\{Environment.UserName}".ToUpperInvariant();
  private static MongoSpecialistJob? Read(BsonDocument? doc) => doc is null ? null :
    JsonSerializer.Deserialize<MongoSpecialistJob>(doc["payload"].AsString)! with
    {
      Status = doc["status"].AsString,
      Phase = doc["phase"].AsString,
      StartedAt = doc.GetValue("startedAt", BsonNull.Value).IsBsonNull ? null : doc["startedAt"].ToUniversalTime(),
    };

  public async Task<MongoSpecialistJob> RequestAsync(Guid executionId, string task, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(task)) throw new ArgumentException("Informe a tarefa do especialista.");
    await reviews.RequireAsync(executionId, [], ct);
    var execution = await executions.GetByIdAsync(executionId, ct) ?? throw new InvalidOperationException("Execucao ausente.");
    var job = new MongoSpecialistJob(executionId, Guid.NewGuid(), execution.ProjectId, execution.OwnerUserId,
      task, "queued", "aguardando-especialista", DateTime.UtcNow, Machine, Account);
    var filter = new BsonDocument { { "_id", executionId.ToString() }, { "status", new BsonDocument("$nin", new BsonArray { "queued", "running" }) } };
    var doc = new BsonDocument { { "requestId", job.RequestId.ToString() }, { "status", job.Status }, { "phase", job.Phase },
      { "machine", Machine }, { "account", Account }, { "createdAt", job.CreatedAt }, { "startedAt", BsonNull.Value }, { "payload", JsonSerializer.Serialize(job) } };
    try { await _jobs.UpdateOneAsync(filter, new BsonDocument("$set", doc), new UpdateOptions { IsUpsert = true }, ct); }
    catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey) { }
    return Read(await _jobs.Find(new BsonDocument("_id", executionId.ToString())).FirstAsync(ct))!;
  }

  public async Task<MongoSpecialistJob?> StatusAsync(Guid executionId, CancellationToken ct)
  {
    await reviews.EnsureAccessAsync(executionId, ct);
    var job = Read(await _jobs.Find(new BsonDocument("_id", executionId.ToString())).FirstOrDefaultAsync(ct));
    if (job?.Status == "running" && job.StartedAt < DateTime.UtcNow.AddMinutes(-21))
    {
      await FinishAsync(job, null, "Especialista interrompido ou excedeu o prazo. Nenhuma nova tentativa foi disparada.", ct);
      job = Read(await _jobs.Find(new BsonDocument("_id", executionId.ToString())).FirstOrDefaultAsync(ct));
    }
    return job;
  }

  public async Task<MongoSpecialistJob?> ClaimAsync(CancellationToken ct)
    => Read(await _jobs.FindOneAndUpdateAsync(new BsonDocument { { "status", "queued" }, { "machine", Machine }, { "account", Account } },
      new BsonDocument("$set", new BsonDocument { { "status", "running" }, { "phase", "preparando-contexto" }, { "startedAt", DateTime.UtcNow } }),
      new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After, Sort = new BsonDocument("createdAt", 1) }, ct));

  public Task PhaseAsync(Guid executionId, string phase, CancellationToken ct)
    => _jobs.UpdateOneAsync(new BsonDocument { { "_id", executionId.ToString() }, { "status", "running" } },
      new BsonDocument("$set", new BsonDocument("phase", phase)), cancellationToken: ct);

  public Task FinishAsync(MongoSpecialistJob job, string? output, string? error, CancellationToken ct)
  {
    var done = job with { Status = error is null ? "completed" : "failed", Phase = error is null ? "chamada-encerrada" : job.Phase,
      Output = output, Error = error, FinishedAt = DateTime.UtcNow };
    var update = new BsonDocument { { "status", done.Status }, { "payload", JsonSerializer.Serialize(done) } };
    if (error is null) update["phase"] = done.Phase;
    return _jobs.UpdateOneAsync(new BsonDocument { { "_id", job.ExecutionId.ToString() }, { "requestId", job.RequestId.ToString() }, { "status", "running" } },
      new BsonDocument("$set", update), cancellationToken: ct);
  }
}
