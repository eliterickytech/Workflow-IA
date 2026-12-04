using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.RAG.Indexing;

/// <summary>
/// Backfills execution memories (RIC-48): pages through terminal workflow executions
/// (Completed, Failed, Rejected), skips the ones that already have a document in
/// rag_execution_memories (idempotent) and distills the remaining ones.
/// </summary>
public class MemoryBackfillService : IRagMemoryBackfill
{
  private const int PageSize = 100;

  private static readonly EExecutionStatus[] TerminalStatuses =
  {
    EExecutionStatus.Completed,
    EExecutionStatus.Failed,
    EExecutionStatus.Rejected
  };

  private readonly IWorkflowExecutionRepository _executions;
  private readonly IMongoCollection<ExecutionMemoryDocument> _executionMemories;
  private readonly IRagMemoryDistiller _distiller;
  private readonly ILogger<MemoryBackfillService> _logger;

  public MemoryBackfillService(
    IWorkflowExecutionRepository executions,
    IMongoDatabase database,
    IRagMemoryDistiller distiller,
    ILogger<MemoryBackfillService> logger)
  {
    _executions = executions;
    _executionMemories = database.GetCollection<ExecutionMemoryDocument>("rag_execution_memories");
    _distiller = distiller;
    _logger = logger;
  }

  public async Task<MemoryDistillationBackfillResult> BackfillAsync(
    Action<string>? progress = null,
    CancellationToken ct = default)
  {
    var distilledIds = new HashSet<Guid>(
      await _executionMemories
        .Find(FilterDefinition<ExecutionMemoryDocument>.Empty)
        .Project(x => x.ExecutionId)
        .ToListAsync(ct));

    var scanned = 0;
    var alreadyDistilled = 0;
    var distilled = 0;
    var failed = 0;

    foreach (var status in TerminalStatuses)
    {
      var page = 1;
      while (true)
      {
        ct.ThrowIfCancellationRequested();

        var (items, total) = await _executions.ListAsync(
          status, null, null, null, null, page, PageSize, null, null, null, ct);

        if (items.Count == 0)
          break;

        foreach (var execution in items)
        {
          ct.ThrowIfCancellationRequested();
          scanned++;

          if (distilledIds.Contains(execution.Id))
          {
            alreadyDistilled++;
            continue;
          }

          try
          {
            await _distiller.DistillAsync(execution, ct);
            distilledIds.Add(execution.Id);
            distilled++;
            progress?.Invoke($"[{status}] {execution.Id} distilled ({execution.ActivityName ?? "no activity"})");
          }
          catch (Exception ex) when (ex is not OperationCanceledException)
          {
            failed++;
            _logger.LogWarning(ex, "Backfill distillation failed for execution {ExecutionId}.", execution.Id);
            progress?.Invoke($"[{status}] {execution.Id} FAILED: {ex.Message}");
          }
        }

        if (page * PageSize >= total)
          break;

        page++;
      }
    }

    _logger.LogInformation(
      "Memory distillation backfill finished. Scanned={Scanned} AlreadyDistilled={AlreadyDistilled} Distilled={Distilled} Failed={Failed}",
      scanned,
      alreadyDistilled,
      distilled,
      failed);

    return new MemoryDistillationBackfillResult(scanned, alreadyDistilled, distilled, failed);
  }
}
