using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>
/// Decorator de <see cref="IWorkflowExecutionRepository"/> que publica os eventos de dominio
/// acumulados na execucao, depois de persistir.
///
/// <para>Segue o mesmo desenho do <see cref="RealtimeDispatchingExecutionRepository"/> — que
/// nasceu justamente porque nao havia despacho de evento e o tempo real precisava de um gancho
/// pos-save. A diferenca e que aqui o gancho e generico: quem quiser reagir a uma execucao
/// encerrada escreve um <c>INotificationHandler</c> e nao encosta no repositorio.</para>
///
/// <para><c>AddAsync</c>, <c>UpdateAsync</c> e a reivindicacao despacham. Os demais metodos sao
/// leitura ou atualizacao parcial por filtro (heartbeat), que nao materializam o aggregate e
/// portanto nao produzem evento.</para>
/// </summary>
public sealed class DomainEventDispatchingExecutionRepository : IWorkflowExecutionRepository
{
  private readonly IWorkflowExecutionRepository _inner;
  private readonly IDomainEventDispatcher _dispatcher;

  public DomainEventDispatchingExecutionRepository(
    IWorkflowExecutionRepository inner,
    IDomainEventDispatcher dispatcher)
  {
    _inner = inner;
    _dispatcher = dispatcher;
  }

  public async Task AddAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    await _inner.AddAsync(execution, ct);
    await _dispatcher.DispatchAsync(execution, ct);
  }

  public async Task UpdateAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    await _inner.UpdateAsync(execution, ct);
    await _dispatcher.DispatchAsync(execution, ct);
  }

  public Task<WorkflowExecution?> GetByIdAsync(Guid id, CancellationToken ct = default)
    => _inner.GetByIdAsync(id, ct);

  /// <summary>
  /// A reivindicacao aplica <see cref="WorkflowExecution.TryClaim"/> no aggregate materializado,
  /// e com ele vem o <c>WorkflowStartedEvent</c>.
  ///
  /// <para>Enquanto o claim mudava o status apenas por filtro, a instancia devolvida vinha do
  /// banco ja gravada e nao acumulava evento nenhum — o inicio de toda execucao conduzida por
  /// worker passava despercebido por qualquer assinante.</para>
  /// </summary>
  /// <param name="owner">Identificacao do worker que reivindica.</param>
  /// <param name="now">Instante da reivindicacao.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>A execucao reivindicada, ou null quando a fila esta vazia.</returns>
  public async Task<WorkflowExecution?> TryClaimNextQueuedAsync(
    string owner, DateTime now, CancellationToken ct = default, string? machineName = null)
  {
    var claimed = await _inner.TryClaimNextQueuedAsync(owner, now, ct, machineName);
    if (claimed is not null)
      await _dispatcher.DispatchAsync(claimed, ct);

    return claimed;
  }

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
}
