using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Golden-set evaluation of the RAG retrieval quality (RIC-47): runs every active
/// question of rag_eval_questions through the retrieval pipeline, computes hit@k and
/// MRR against the expected sources and persists the run in rag_eval_runs.
/// </summary>
public interface IRagEvaluator
{
  /// <summary>
  /// Executes the golden-set evaluation and persists the run.
  /// </summary>
  /// <param name="topK">Number of results retrieved per question.</param>
  /// <param name="progress">Optional per-question progress callback.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The run summary, including the delta against the previous run.</returns>
  Task<RagEvalRunSummary> RunAsync(
    int topK = 10,
    Action<string>? progress = null,
    CancellationToken ct = default);
}
