using System.Collections.Concurrent;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;

namespace PeopleBudget.Orchestrator.IntegrationTests;

public sealed class TestExecutionBackendState
{
  private readonly ConcurrentQueue<AgentExecutionResult> _queuedResults = new();

  public void EnqueueSuccess(string output)
    => _queuedResults.Enqueue(new AgentExecutionResult("test-backend", true, output, StandardOutput: output));

  public void EnqueueFailure(string error)
    => _queuedResults.Enqueue(new AgentExecutionResult("test-backend", false, string.Empty, error, StandardError: error));

  public void Reset()
  {
    while (_queuedResults.TryDequeue(out _))
    {
    }
  }

  internal bool TryDequeue(out AgentExecutionResult result)
  {
    if (_queuedResults.TryDequeue(out var dequeued))
    {
      result = dequeued;
      return true;
    }

    result = default!;
    return false;
  }
}

public sealed class TestAgentExecutionBackendResolver : IAgentExecutionBackendResolver
{
  private readonly TestExecutionBackendState _state;

  public TestAgentExecutionBackendResolver(TestExecutionBackendState state)
  {
    _state = state;
  }

  public Task<AgentExecutionResult> ExecuteAsync(AgentExecutionRequest request, CancellationToken ct = default)
  {
    if (_state.TryDequeue(out var result))
      return Task.FromResult(result);

    var fallback = new AgentExecutionResult(
      "test-backend",
      true,
      "NO_REPOSITORY_CHANGES",
      StandardOutput: $"Fallback output for {request.Agent.Name}");

    return Task.FromResult(fallback);
  }
}
