using System.Collections.Concurrent;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.AgentFramework.Approval;

/// <summary>
/// Rendezvous em memoria (process-global, singleton) entre quem AGUARDA e quem DECIDE. O timeout do
/// waiter e a conclusao humana disputam o mesmo <see cref="TaskCompletionSource{TResult}"/> via
/// <c>TrySetResult</c> — quem vencer primeiro define a decisao, garantindo o fail-closed atomicamente.
/// </summary>
public sealed class ApprovalWaiterRegistry : IApprovalWaiterRegistry
{
  private readonly ConcurrentDictionary<Guid, TaskCompletionSource<ApprovalDecision?>> _waiters = new();

  /// <inheritdoc />
  public async Task<ApprovalDecision?> WaitAsync(Guid requestId, TimeSpan timeout, CancellationToken ct)
  {
    var completion = new TaskCompletionSource<ApprovalDecision?>(TaskCreationOptions.RunContinuationsAsynchronously);
    _waiters[requestId] = completion;

    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeoutCts.CancelAfter(timeout);
    using var registration = timeoutCts.Token.Register(() => completion.TrySetResult(null));

    try
    {
      return await completion.Task;
    }
    finally
    {
      _waiters.TryRemove(requestId, out _);
    }
  }

  /// <inheritdoc />
  public bool TryComplete(ApprovalDecision decision)
  {
    if (_waiters.TryGetValue(decision.RequestId, out var completion) && completion.TrySetResult(decision))
    {
      _waiters.TryRemove(decision.RequestId, out _);
      return true;
    }

    return false;
  }
}
