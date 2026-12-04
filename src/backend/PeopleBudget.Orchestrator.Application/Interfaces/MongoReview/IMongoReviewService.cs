using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;

public interface IMongoReviewService
{
  Task EnsureAccessAsync(Guid executionId, CancellationToken ct);
  Task RequireAsync(Guid executionId, IReadOnlyCollection<string> repositories, CancellationToken ct);
  Task<MongoReviewRecord> BeginAsync(Guid executionId, string repository, CancellationToken ct, Guid? runId = null);
  Task<MongoReviewRecord> SubmitAsync(Guid reviewId, MongoReviewSubmission submission, CancellationToken ct);
  Task<MongoReadCapture> CaptureAsync(Guid reviewId, MongoCaptureRequest request, CancellationToken ct);
  Task<Guid> StartSpecialistInvocationAsync(Guid executionId, CancellationToken ct);
  Task RecordSpecialistInvocationAsync(Guid executionId, Guid runId, bool success, CancellationToken ct);
  Task<MongoReviewGate> CheckAsync(Guid executionId, string repository, string revision, CancellationToken ct);
  Task<MongoEfficiencyDashboard> DashboardAsync(DateTime from, DateTime to, CancellationToken ct);
  Task<MongoReviewDetail> DetailAsync(Guid reviewId, CancellationToken ct);

  /// <summary>Linha de base do repositorio na atividade da execucao, para o gate de entrega do harness.</summary>
  Task<MongoBaselineStatus> BaselineAsync(Guid executionId, string repository, CancellationToken ct);
}

public interface IMongoReviewRevision
{
  Task<string> ReadAsync(Guid executionId, string repository, CancellationToken ct);
  Task<MongoReviewScope?> ScopeAsync(Guid executionId, string repository, CancellationToken ct)
    => Task.FromResult<MongoReviewScope?>(null);
}

public interface IMongoSpecialistRunner
{
  Task<string> RunAsync(Guid executionId, string task, CancellationToken ct);
}
