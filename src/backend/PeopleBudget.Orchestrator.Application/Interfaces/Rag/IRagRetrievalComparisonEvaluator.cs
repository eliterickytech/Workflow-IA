using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Comparativo OBJETIVO Vetorial x BM25: roda as perguntas ativas de <c>rag_eval_questions</c>
/// pelo <see cref="IRagRetrievalComparer"/> (mesmo top-K e escopo nos dois lados), mede
/// hit@1/3/5, MRR, tempo medio e vitorias exclusivas de cada metodo e grava a rodada em
/// <c>rag_eval_compare_runs</c>, para comparar rodadas ao longo do tempo.
/// </summary>
public interface IRagRetrievalComparisonEvaluator
{
  /// <summary>Executa e grava uma rodada.</summary>
  /// <param name="topK">Trechos por metodo (o mesmo nos dois lados).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>A rodada gravada.</returns>
  Task<RetrievalEvalComparison> RunAsync(int topK = 10, CancellationToken ct = default);

  /// <summary>Ultima rodada gravada, ou nulo.</summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>A rodada mais recente.</returns>
  Task<RetrievalEvalComparison?> GetLatestAsync(CancellationToken ct = default);
}
