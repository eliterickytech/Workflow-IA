using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>
/// Decorator de <see cref="IWorkflowExecutionRepository"/> que, apos persistir
/// uma execucao, empurra o resumo atual para os clientes via
/// <see cref="IRealtimeNotifier"/>. Cobre todos os caminhos de escrita
/// (tracking-only e MAF), sem depender de despacho de domain events.
/// Falhas de notificacao sao logadas e nunca propagadas (o save ja ocorreu).
/// </summary>
public sealed class RealtimeDispatchingExecutionRepository : IWorkflowExecutionRepository
{
  private readonly IWorkflowExecutionRepository _inner;
  private readonly IRealtimeNotifier _notifier;
  private readonly ILogger<RealtimeDispatchingExecutionRepository> _logger;

  public RealtimeDispatchingExecutionRepository(
    IWorkflowExecutionRepository inner,
    IRealtimeNotifier notifier,
    ILogger<RealtimeDispatchingExecutionRepository> logger)
  {
    _inner = inner;
    _notifier = notifier;
    _logger = logger;
  }

  public async Task AddAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    await _inner.AddAsync(execution, ct);
    await NotifySafeAsync("ExecutionStarted", execution, ct);
  }

  public async Task UpdateAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    await _inner.UpdateAsync(execution, ct);
    await NotifySafeAsync("ExecutionChanged", execution, ct);
  }

  public Task<WorkflowExecution?> GetByIdAsync(Guid id, CancellationToken ct = default)
    => _inner.GetByIdAsync(id, ct);

  /// <summary>
  /// A reivindicacao muda o status de enfileirada para em execucao, entao a tela precisa saber —
  /// sem isso a execucao continuaria aparecendo na fila enquanto ja estaria rodando.
  /// </summary>
  public async Task<WorkflowExecution?> TryClaimNextQueuedAsync(
    string owner, DateTime now, CancellationToken ct = default, string? machineName = null)
  {
    var claimed = await _inner.TryClaimNextQueuedAsync(owner, now, ct, machineName);
    if (claimed != null) await NotifySafeAsync("ExecutionChanged", claimed, ct);
    return claimed;
  }

  /// <summary>Heartbeat nao muda nada visivel; notificar a cada batida so geraria ruido.</summary>
  public Task<bool> TouchClaimAsync(Guid executionId, string owner, DateTime now, CancellationToken ct = default, string? machineName = null)
    => _inner.TouchClaimAsync(executionId, owner, now, ct);

  public Task<bool> IsCancellationRequestedAsync(Guid executionId, CancellationToken ct = default)
    => _inner.IsCancellationRequestedAsync(executionId, ct);

  public Task<WorkflowExecution?> FindOpenByActivityAsync(Guid activityId, CancellationToken ct = default)
    => _inner.FindOpenByActivityAsync(activityId, ct);

  public Task<IReadOnlyList<WorkflowExecution>> ListExpiredClaimsAsync(
    DateTime now, TimeSpan maxSilence, CancellationToken ct = default)
    => _inner.ListExpiredClaimsAsync(now, maxSilence, ct);

  public Task<(IReadOnlyList<WorkflowExecution> Items, int Total)> ListAsync(
    EExecutionStatus? status, string? workflow, string? issue,
    DateTime? from, DateTime? to, int page, int pageSize,
    string? ownerUserId = null, Guid? activityId = null,
    IReadOnlyCollection<Guid>? allowedProjectIds = null, CancellationToken ct = default,
    bool latestPerActivity = false)
    => _inner.ListAsync(status, workflow, issue, from, to, page, pageSize, ownerUserId, activityId, allowedProjectIds, ct, latestPerActivity);

  public Task<IReadOnlyDictionary<Guid, ActivityUsageSummary>> GetUsageByActivitiesAsync(
    IReadOnlyCollection<Guid> activityIds, CancellationToken ct = default)
    => _inner.GetUsageByActivitiesAsync(activityIds, ct);

  public Task<IReadOnlyList<WorkflowExecution>> GetForMetricsAsync(
    DateTime from, DateTime to, string? ownerUserId = null,
    IReadOnlyCollection<Guid>? activityIds = null, IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default)
    => _inner.GetForMetricsAsync(from, to, ownerUserId, activityIds, allowedProjectIds, ct);

  private async Task NotifySafeAsync(string eventType, WorkflowExecution execution, CancellationToken ct)
  {
    try
    {
      await _notifier.ExecutionChangedAsync(eventType, execution.ToSummaryDto(), ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex,
        "Falha ao notificar tempo real ({EventType}) para execucao {ExecutionId}.",
        eventType, execution.Id);
    }
  }
}
