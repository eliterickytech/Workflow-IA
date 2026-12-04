using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>
/// Totals of a memory distillation backfill run.
/// </summary>
/// <param name="Scanned">Terminal executions scanned.</param>
/// <param name="AlreadyDistilled">Executions skipped because a memory already exists.</param>
/// <param name="Distilled">Executions distilled by this run.</param>
/// <param name="Failed">Executions whose distillation failed.</param>
public record MemoryDistillationBackfillResult(
  int Scanned,
  int AlreadyDistilled,
  int Distilled,
  int Failed);
