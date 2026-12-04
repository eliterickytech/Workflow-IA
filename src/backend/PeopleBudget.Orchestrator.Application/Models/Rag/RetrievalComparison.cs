namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>Resultado de um metodo de busca no comparativo Vetorial x BM25.</summary>
/// <param name="Method"><c>vector</c> ou <c>bm25</c>.</param>
/// <param name="Status"><c>ok</c>, <c>sem-resultado</c> ou <c>indisponivel</c>.</param>
/// <param name="Reason">Motivo quando o lado nao rodou ou nao achou nada.</param>
/// <param name="ElapsedMs">Tempo da recuperacao (no vetorial inclui gerar o embedding da pergunta).</param>
/// <param name="Hits">Trechos recuperados, na ordem do ranking.</param>
public record RetrievalSideResult(
  string Method,
  string Status,
  string? Reason,
  int ElapsedMs,
  IReadOnlyList<KeywordKnowledgeHit> Hits);

/// <summary>Metricas de sobreposicao entre os dois rankings, calculadas sobre o <c>source</c>.</summary>
/// <param name="CommonSources">Fontes distintas presentes nos dois rankings.</param>
/// <param name="Jaccard">Intersecao sobre uniao das fontes distintas (0 quando ambos vazios).</param>
/// <param name="VectorTopRankInBm25">Posicao (1-based) da fonte top do vetorial no BM25; nulo se ausente.</param>
/// <param name="Bm25TopRankInVector">Posicao (1-based) da fonte top do BM25 no vetorial; nulo se ausente.</param>
public record RetrievalComparisonMetrics(
  int CommonSources,
  double Jaccard,
  int? VectorTopRankInBm25,
  int? Bm25TopRankInVector)
{
  /// <summary>
  /// Calcula as metricas a partir das fontes de cada ranking. A comparacao ignora caixa e
  /// barra invertida: a mesma fonte indexada de Windows e de Linux tem que contar como uma.
  /// </summary>
  /// <param name="vector">Fontes do vetorial, em ordem de ranking.</param>
  /// <param name="bm25">Fontes do BM25, em ordem de ranking.</param>
  /// <returns>As metricas.</returns>
  public static RetrievalComparisonMetrics Compute(IReadOnlyList<string> vector, IReadOnlyList<string> bm25)
  {
    var vectorKeys = vector.Select(Normalize).Where(k => k.Length > 0).ToList();
    var bm25Keys = bm25.Select(Normalize).Where(k => k.Length > 0).ToList();

    var vectorSet = vectorKeys.ToHashSet(StringComparer.Ordinal);
    var bm25Set = bm25Keys.ToHashSet(StringComparer.Ordinal);
    var common = vectorSet.Intersect(bm25Set).Count();
    var union = vectorSet.Union(bm25Set).Count();

    return new RetrievalComparisonMetrics(
      common,
      union == 0 ? 0 : Math.Round((double)common / union, 4),
      RankOf(vectorKeys.FirstOrDefault(), bm25Keys),
      RankOf(bm25Keys.FirstOrDefault(), vectorKeys));
  }

  private static int? RankOf(string? key, IReadOnlyList<string> ranking)
  {
    if (key is null) return null;
    var index = ranking.ToList().IndexOf(key);
    return index < 0 ? null : index + 1;
  }

  private static string Normalize(string? source)
    => (source ?? string.Empty).Replace('\\', '/').Trim().ToLowerInvariant();
}

/// <summary>Os dois lados do comparativo e as metricas entre eles.</summary>
/// <param name="Vector">Lado vetorial.</param>
/// <param name="Bm25">Lado BM25.</param>
/// <param name="Metrics">Sobreposicao entre os rankings.</param>
public record RetrievalComparisonResult(
  RetrievalSideResult Vector,
  RetrievalSideResult Bm25,
  RetrievalComparisonMetrics Metrics);
