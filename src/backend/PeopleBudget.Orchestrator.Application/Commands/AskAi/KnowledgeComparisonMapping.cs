using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;

namespace PeopleBudget.Orchestrator.Application.Commands.AskAi;

/// <summary>
/// Conversao do comparativo Vetorial x BM25 entre o DTO da tela e o que fica gravado na troca.
/// Um lugar so para o handler do <c>ask</c> (grava) e a consulta do historico (reabre).
/// </summary>
internal static class KnowledgeComparisonMapping
{
  /// <summary>DTO da resposta -&gt; comparativo gravado no historico.</summary>
  /// <param name="dto">Comparativo devolvido a tela.</param>
  /// <returns>O comparativo do dominio.</returns>
  public static KnowledgeQaComparison ToDomain(KnowledgeComparisonDto dto)
    => KnowledgeQaComparison.Create(
      ToDomain(dto.Vector),
      ToDomain(dto.Bm25),
      dto.Metrics.CommonSources,
      dto.Metrics.Jaccard,
      dto.Metrics.VectorTopRankInBm25,
      dto.Metrics.Bm25TopRankInVector);

  /// <summary>Comparativo gravado -&gt; DTO, com o voto.</summary>
  /// <param name="comparison">Comparativo do historico.</param>
  /// <returns>O DTO.</returns>
  public static KnowledgeComparisonDto ToDto(KnowledgeQaComparison comparison)
    => new(
      ToDto("vector", comparison.Vector),
      ToDto("bm25", comparison.Bm25),
      new KnowledgeComparisonMetricsDto(
        comparison.CommonSources,
        comparison.Jaccard,
        comparison.VectorTopRankInBm25,
        comparison.Bm25TopRankInVector),
      comparison.Vote);

  /// <summary>Placar do dominio -&gt; DTO, com os percentuais sobre os votados.</summary>
  /// <param name="stats">Placar agregado.</param>
  /// <returns>O DTO.</returns>
  public static KnowledgeComparisonScoreDto ToDto(KnowledgeQaComparisonStats stats)
  {
    double Pct(int count) => stats.Voted == 0 ? 0 : Math.Round(100.0 * count / stats.Voted, 1);
    double? Ms(double? value) => value is { } v ? Math.Round(v) : null;

    return new KnowledgeComparisonScoreDto(
      stats.TotalComparisons,
      stats.Voted,
      stats.VectorWins,
      stats.Bm25Wins,
      stats.Ties,
      stats.None,
      Pct(stats.VectorWins),
      Pct(stats.Bm25Wins),
      Pct(stats.Ties),
      Pct(stats.None),
      Ms(stats.AvgVectorMs),
      Ms(stats.AvgBm25Ms));
  }

  private static KnowledgeQaComparisonSide ToDomain(KnowledgeComparisonSideDto side)
    => KnowledgeQaComparisonSide.Create(
      side.Status,
      side.Reason,
      side.ElapsedMs,
      side.GenerationMs,
      side.Answer,
      side.Sources.Select(s => KnowledgeQaComparisonSource.Create(s.Title, s.Source, s.Snippet, s.Score)));

  private static KnowledgeComparisonSideDto ToDto(string method, KnowledgeQaComparisonSide side)
    => new(
      method,
      side.Status,
      side.Reason,
      side.ElapsedMs,
      side.GenerationMs,
      side.Answer,
      side.Sources.Select(s => new KnowledgeSourceDto(s.Title, s.Source, s.Snippet, method, s.Score)).ToList());
}
