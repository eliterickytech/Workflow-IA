using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
namespace PeopleBudget.Orchestrator.AgentFramework.Approval;

/// <summary>
/// Servico unico de aprovacao (plan.md sec.12.3). Ordem de decisao em <see cref="RequestAsync"/>:
/// policy Deny &gt; policy Allow &gt; gate humano (Ask) com deadline. Fail-closed universal: qualquer
/// timeout/erro/cancelamento vira Deny com <see cref="EApprovalDecidedBy.Timeout"/>. A coordenacao do
/// waiter fica no <see cref="IApprovalWaiterRegistry"/> (memoria); o registro e persistido no store.
/// </summary>
public sealed class ApprovalService : IApprovalService
{
  private readonly IApprovalPolicy _policy;
  private readonly IApprovalStore _store;
  private readonly IApprovalWaiterRegistry _waiters;
  private readonly ApprovalOptions _options;
  private readonly ILogger<ApprovalService> _logger;

  public ApprovalService(
    IApprovalPolicy policy,
    IApprovalStore store,
    IApprovalWaiterRegistry waiters,
    IOptions<ApprovalOptions> options,
    ILogger<ApprovalService> logger)
  {
    _policy = policy;
    _store = store;
    _waiters = waiters;
    _options = options.Value;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<ApprovalDecision> RequestAsync(ApprovalRequest request, CancellationToken ct)
  {
    try
    {
      var outcome = _policy.Evaluate(request);
      if (outcome == EApprovalPolicyOutcome.Deny)
        return await ResolveByPolicyAsync(request, EApprovalDecisionKind.Deny, ct);
      if (outcome == EApprovalPolicyOutcome.Allow)
        return await ResolveByPolicyAsync(request, EApprovalDecisionKind.Allow, ct);

      await _store.SaveAsync(request, ct);

      var decision = await _waiters.WaitAsync(request.RequestId, _options.HumanGateTimeout, ct);
      if (decision is not null)
        return decision;

      return await DenyByFailClosedAsync(request.RequestId, "Approval timed out.", ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Approval request {RequestId} failed; failing closed (deny).", request.RequestId);
      return await DenyByFailClosedAsync(request.RequestId, "Approval failed; denied by fail-closed policy.", ct);
    }
  }

  /// <inheritdoc />
  public async Task<bool> SubmitDecisionAsync(
    Guid requestId,
    EApprovalDecisionKind decision,
    string? reason,
    IReadOnlyDictionary<string, object?>? modifiedInput,
    CancellationToken ct)
  {
    var resolved = new ApprovalDecision(
      requestId, decision, reason, modifiedInput, EApprovalDecidedBy.Human, DateTime.UtcNow);

    if (!_waiters.TryComplete(resolved))
      return false;

    await _store.ResolveAsync(resolved, ct);
    return true;
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<ApprovalRequest>> ListPendingAsync(CancellationToken ct)
    => _store.ListPendingAsync(ct);

  /// <inheritdoc />
  public Task<ApprovalRequest?> GetAsync(Guid requestId, CancellationToken ct)
    => _store.GetAsync(requestId, ct);

  private async Task<ApprovalDecision> ResolveByPolicyAsync(
    ApprovalRequest request,
    EApprovalDecisionKind kind,
    CancellationToken ct)
  {
    await _store.SaveAsync(request, ct);
    var decision = new ApprovalDecision(
      request.RequestId, kind, $"Resolved by policy: {kind}.", null, EApprovalDecidedBy.Policy, DateTime.UtcNow);
    await _store.ResolveAsync(decision, ct);
    return decision;
  }

  private async Task<ApprovalDecision> DenyByFailClosedAsync(Guid requestId, string reason, CancellationToken ct)
  {
    var denied = new ApprovalDecision(
      requestId, EApprovalDecisionKind.Deny, reason, null, EApprovalDecidedBy.Timeout, DateTime.UtcNow);

    try
    {
      await _store.ResolveAsync(denied, ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Failed to persist fail-closed denial for {RequestId}.", requestId);
    }

    return denied;
  }
}
