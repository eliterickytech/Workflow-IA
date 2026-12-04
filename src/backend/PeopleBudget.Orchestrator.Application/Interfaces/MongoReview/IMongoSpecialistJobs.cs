namespace PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;

public sealed record MongoSpecialistJob(Guid ExecutionId, Guid RequestId, Guid? ProjectId,
  string? OwnerUserId, string Task, string Status, string Phase, DateTime CreatedAt,
  string Machine, string Account, DateTime? StartedAt = null, DateTime? FinishedAt = null,
  string? Output = null, string? Error = null);

/// <summary>Pedidos persistidos: a chamada MCP nao fica aberta enquanto o especialista trabalha.</summary>
public interface IMongoSpecialistJobs
{
  Task<MongoSpecialistJob> RequestAsync(Guid executionId, string task, CancellationToken ct);
  Task<MongoSpecialistJob?> StatusAsync(Guid executionId, CancellationToken ct);
  Task<MongoSpecialistJob?> ClaimAsync(CancellationToken ct);
  Task PhaseAsync(Guid executionId, string phase, CancellationToken ct);
  Task FinishAsync(MongoSpecialistJob job, string? output, string? error, CancellationToken ct);
}
