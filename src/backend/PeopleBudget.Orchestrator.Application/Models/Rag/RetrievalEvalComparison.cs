namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>Resultado de uma pergunta do conjunto de referencia nos dois metodos.</summary>
/// <param name="QuestionId">Id da pergunta em <c>rag_eval_questions</c>.</param>
/// <param name="Question">Texto da pergunta.</param>
/// <param name="VectorStatus">Status do lado vetorial (<c>ok</c>, <c>sem-resultado</c>, <c>indisponivel</c>).</param>
/// <param name="VectorRank">Posicao (1-based) da primeira fonte esperada no vetorial; nulo se errou.</param>
/// <param name="VectorMs">Tempo do vetorial.</param>
/// <param name="Bm25Status">Status do lado BM25.</param>
/// <param name="Bm25Rank">Posicao da primeira fonte esperada no BM25; nulo se errou.</param>
/// <param name="Bm25Ms">Tempo do BM25.</param>
/// <param name="VectorReason">Motivo quando o vetorial ficou indisponivel.</param>
public record RetrievalEvalQuestionOutcome(
  Guid QuestionId,
  string Question,
  string VectorStatus,
  int? VectorRank,
  int VectorMs,
  string Bm25Status,
  int? Bm25Rank,
  int Bm25Ms,
  string? VectorReason = null);

/// <summary>
/// Metricas de um metodo no conjunto de referencia. Taxas e medias sao sobre as perguntas
/// <see cref="Evaluated"/> (em que o metodo rodou); com nenhuma avaliada o metodo vem
/// <c>indisponivel</c> e as metricas nulas, em vez de zero inventado.
/// </summary>
/// <param name="Method"><c>vector</c> ou <c>bm25</c>.</param>
/// <param name="Status"><c>ok</c> ou <c>indisponivel</c>.</param>
/// <param name="Reason">Motivo da indisponibilidade.</param>
/// <param name="Evaluated">Perguntas em que o metodo rodou.</param>
/// <param name="Unavailable">Perguntas em que o metodo nao pode rodar.</param>
/// <param name="HitAt1">Perguntas com a fonte esperada em 1o.</param>
/// <param name="HitAt3">Perguntas com a fonte esperada no top 3.</param>
/// <param name="HitAt5">Perguntas com a fonte esperada no top 5.</param>
/// <param name="Mrr">Media do inverso da posicao (0 para erro), sobre as avaliadas.</param>
/// <param name="AvgMs">Tempo medio de busca, sobre as avaliadas.</param>
/// <param name="ExclusiveWins">Perguntas que este metodo acertou (fonte esperada no top-K) e o outro nao,
/// contadas so onde os dois rodaram.</param>
public record RetrievalEvalMethodSummary(
  string Method,
  string Status,
  string? Reason,
  int Evaluated,
  int Unavailable,
  int? HitAt1,
  int? HitAt3,
  int? HitAt5,
  double? Mrr,
  double? AvgMs,
  int? ExclusiveWins);

/// <summary>Rodada do comparativo Vetorial x BM25 sobre o conjunto de referencia.</summary>
public record RetrievalEvalComparison(
  Guid RunId,
  DateTime RunAt,
  int TopK,
  int Questions,
  RetrievalEvalMethodSummary Vector,
  RetrievalEvalMethodSummary Bm25,
  IReadOnlyList<RetrievalEvalQuestionOutcome> PerQuestion);

/// <summary>Calculo puro das metricas comparativas do conjunto de referencia.</summary>
public static class RetrievalEvalComparisonCalculator
{
  private const string Unavailable = "indisponivel";

  /// <summary>
  /// Posicao (1-based) do primeiro trecho cuja fonte casa com alguma esperada, pela mesma
  /// regra do <c>RagEvaluator</c>: contem ou termina com, sem caixa, barras normalizadas.
  /// </summary>
  /// <param name="sources">Fontes do ranking, em ordem.</param>
  /// <param name="expected">Fontes aceitas como acerto.</param>
  /// <returns>A posicao, ou nulo quando nenhuma casou.</returns>
  public static int? RankOf(IReadOnlyList<string> sources, IReadOnlyCollection<string> expected)
  {
    var targets = expected.Select(Normalize).Where(e => e.Length > 0).ToList();
    for (var i = 0; i < sources.Count; i++)
    {
      var candidate = Normalize(sources[i]);
      if (targets.Any(t => candidate.Contains(t, StringComparison.OrdinalIgnoreCase)))
        return i + 1;
    }
    return null;
  }

  /// <summary>Consolida as metricas dos dois metodos a partir do resultado por pergunta.</summary>
  /// <param name="outcomes">Resultado por pergunta.</param>
  /// <returns>Resumo do vetorial e do BM25.</returns>
  public static (RetrievalEvalMethodSummary Vector, RetrievalEvalMethodSummary Bm25) Summarize(
    IReadOnlyList<RetrievalEvalQuestionOutcome> outcomes)
  {
    var both = outcomes.Where(o => o.VectorStatus != Unavailable && o.Bm25Status != Unavailable).ToList();

    var vector = Method(
      "vector",
      outcomes.Select(o => (o.VectorStatus, o.VectorRank, o.VectorMs, o.VectorReason)).ToList(),
      both.Count(o => o.VectorRank is not null && o.Bm25Rank is null),
      both.Count > 0);

    var bm25 = Method(
      "bm25",
      outcomes.Select(o => (o.Bm25Status, o.Bm25Rank, o.Bm25Ms, (string?)null)).ToList(),
      both.Count(o => o.Bm25Rank is not null && o.VectorRank is null),
      both.Count > 0);

    return (vector, bm25);
  }

  private static RetrievalEvalMethodSummary Method(
    string method,
    IReadOnlyList<(string Status, int? Rank, int Ms, string? Reason)> rows,
    int exclusiveWins,
    bool comparable)
  {
    var ran = rows.Where(r => r.Status != Unavailable).ToList();
    var unavailable = rows.Count - ran.Count;

    if (ran.Count == 0)
    {
      var reason = rows.Select(r => r.Reason).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r))
                   ?? "O metodo nao rodou em nenhuma pergunta do conjunto.";
      return new RetrievalEvalMethodSummary(method, Unavailable, reason, 0, unavailable,
        null, null, null, null, null, null);
    }

    return new RetrievalEvalMethodSummary(
      method,
      "ok",
      unavailable > 0 ? $"{unavailable} pergunta(s) sem o metodo disponivel ficaram fora das taxas." : null,
      ran.Count,
      unavailable,
      ran.Count(r => r.Rank is <= 1),
      ran.Count(r => r.Rank is <= 3),
      ran.Count(r => r.Rank is <= 5),
      Math.Round(ran.Sum(r => r.Rank is { } rank ? 1.0 / rank : 0) / ran.Count, 4),
      Math.Round(ran.Average(r => r.Ms)),
      comparable ? exclusiveWins : null);
  }

  private static string Normalize(string? value) => (value ?? string.Empty).Replace('\\', '/').Trim();
}
