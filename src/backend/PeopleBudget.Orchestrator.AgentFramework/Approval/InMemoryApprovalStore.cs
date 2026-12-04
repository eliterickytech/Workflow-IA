using System.Collections.Concurrent;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.AgentFramework.Approval;

/// <summary>
/// Store em memoria (singleton) das solicitacoes/decisoes. Serve o core do gate e o dev local; a
/// persistencia duravel (colecao <c>approval_requests</c> no Mongo, necessaria para sobreviver a
/// restart) substitui esta implementacao via DI numa leva seguinte.
/// </summary>
public sealed class InMemoryApprovalStore : IApprovalStore
{
  private sealed record StoredApproval(ApprovalRequest Request, ApprovalDecision? Decision);

  private readonly ConcurrentDictionary<Guid, StoredApproval> _items = new();

  /// <inheritdoc />
  public Task SaveAsync(ApprovalRequest request, CancellationToken ct)
  {
    _items[request.RequestId] = new StoredApproval(request, null);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task<ApprovalRequest?> GetAsync(Guid requestId, CancellationToken ct)
    => Task.FromResult(_items.TryGetValue(requestId, out var stored) ? stored.Request : null);

  /// <inheritdoc />
  public Task ResolveAsync(ApprovalDecision decision, CancellationToken ct)
  {
    _items.AddOrUpdate(
      decision.RequestId,
      _ => new StoredApproval(BuildPlaceholder(decision.RequestId), decision),
      (_, existing) => existing with { Decision = decision });
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<ApprovalRequest>> ListPendingAsync(CancellationToken ct)
  {
    IReadOnlyList<ApprovalRequest> pending = _items.Values
      .Where(item => item.Decision is null)
      .Select(item => item.Request)
      .ToList();
    return Task.FromResult(pending);
  }

  private static ApprovalRequest BuildPlaceholder(Guid requestId)
    => new(
      requestId, EApprovalLevel.Tool, EApprovalRoute.Api, null, null, null, null,
      null, null, requestId, null, null, null, null);
}
