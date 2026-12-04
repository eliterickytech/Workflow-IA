using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Policies;

public class AgentExecutionBackendResolver : IAgentExecutionBackendResolver
{
  private readonly IEnumerable<IAgentExecutionBackend> _backends;
  private readonly IAgentExecutionBackendNameResolver _backendNameResolver;
  private readonly IMongoReviewService? _mongoReviews;

  public AgentExecutionBackendResolver(
    IEnumerable<IAgentExecutionBackend> backends,
    IAgentExecutionBackendNameResolver backendNameResolver,
    IMongoReviewService? mongoReviews = null)
  {
    _backends = backends;
    _backendNameResolver = backendNameResolver;
    _mongoReviews = mongoReviews;
  }

  public async Task<AgentExecutionResult> ExecuteAsync(
    AgentExecutionRequest request,
    CancellationToken ct = default)
  {
    using var actor = MongoReviewActorContext.Enter(new(request.ExecutionId ?? Guid.Empty, request.ProjectId,
      request.UserId?.ToString(), request.Agent.Name, request.MongoReviewRunId));
    if (request.Agent.Name == "ExpertDeveloper" && _mongoReviews is not null && request.ExecutionId is Guid executionId)
      await _mongoReviews.RequireAsync(executionId, request.Projects, ct);
    var backendName = _backendNameResolver.Resolve(request);
    var backend = _backends.FirstOrDefault(item => item.CanHandle(backendName))
      ?? _backends.FirstOrDefault()
      ?? throw new InvalidOperationException("No agent execution backend is registered.");

    return await backend.ExecuteAsync(request, ct);
  }
}
