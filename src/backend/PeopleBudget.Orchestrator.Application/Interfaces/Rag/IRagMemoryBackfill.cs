using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Backfill of execution memories (RIC-48): scans terminal workflow executions that
/// have no corresponding document in rag_execution_memories and distills each one.
/// Idempotent: executions already distilled are skipped.
/// </summary>
public interface IRagMemoryBackfill
{
  /// <summary>
  /// Runs the backfill over every terminal execution without an execution memory.
  /// </summary>
  /// <param name="progress">Optional progress callback (one line per execution).</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>Totals of the backfill run.</returns>
  Task<MemoryDistillationBackfillResult> BackfillAsync(
    Action<string>? progress = null,
    CancellationToken ct = default);
}
