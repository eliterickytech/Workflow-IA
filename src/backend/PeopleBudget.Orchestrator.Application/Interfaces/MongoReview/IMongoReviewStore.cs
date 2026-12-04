using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.Scoping;

namespace PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;

public interface IMongoReviewStore
{
  Task InsertAsync(MongoReviewRecord review, CancellationToken ct);
  Task ReplaceAsync(MongoReviewRecord review, CancellationToken ct);
  Task<MongoReviewRecord?> GetAsync(Guid id, CancellationToken ct);
  Task<IReadOnlyList<MongoReviewRecord>> ForExecutionAsync(Guid executionId, CancellationToken ct);

  /// <summary>Revisoes de todas as execucoes da atividade, mais recentes primeiro (indice projectId, activityId, createdAt).</summary>
  Task<IReadOnlyList<MongoReviewRecord>> ForActivityAsync(Guid projectId, Guid activityId, CancellationToken ct);
  Task<IReadOnlyList<MongoReviewRecord>> ListAsync(ProjectScope scope,
    IReadOnlyCollection<Guid>? activities, string? owner, DateTime from, DateTime to, int limit, CancellationToken ct);
  Task InsertCaptureAsync(MongoReadCapture capture, CancellationToken ct);
  Task<MongoReadCapture?> GetCaptureAsync(Guid id, CancellationToken ct);
  Task SaveInvocationAsync(MongoSpecialistInvocation run, CancellationToken ct);
  Task<MongoSpecialistInvocation?> GetInvocationAsync(Guid id, CancellationToken ct);
}
