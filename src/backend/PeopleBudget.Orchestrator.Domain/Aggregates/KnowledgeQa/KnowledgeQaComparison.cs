namespace PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;

/// <summary>
/// Comparativo Vetorial x BM25 de uma pergunta do "Pergunte para IA": o que cada metodo de
/// busca recuperou, a resposta gerada a partir de cada um, as metricas de sobreposicao e o
/// voto do autor sobre qual respondeu melhor.
///
/// <para>Vive DENTRO da troca (<see cref="KnowledgeQaMessage"/>) e nao numa colecao propria:
/// o voto so faz sentido junto das duas respostas que ele julgou, o historico reabre o
/// comparativo inteiro sem segunda leitura, e apagar a troca apaga o voto junto.</para>
/// </summary>
public class KnowledgeQaComparison
{
  /// <summary>Venceu a busca vetorial.</summary>
  public const string WinnerVector = "vector";

  /// <summary>Venceu a busca BM25.</summary>
  public const string WinnerBm25 = "bm25";

  /// <summary>As duas responderam igualmente bem.</summary>
  public const string WinnerTie = "tie";

  /// <summary>Nenhuma respondeu bem.</summary>
  public const string WinnerNone = "none";

  /// <summary>Votos aceitos.</summary>
  public static readonly IReadOnlyList<string> Winners = [WinnerVector, WinnerBm25, WinnerTie, WinnerNone];

  /// <summary>Lado da busca vetorial.</summary>
  public KnowledgeQaComparisonSide Vector { get; private set; } = default!;

  /// <summary>Lado da busca BM25.</summary>
  public KnowledgeQaComparisonSide Bm25 { get; private set; } = default!;

  /// <summary>Fontes (por <c>source</c>) presentes nos dois rankings.</summary>
  public int CommonSources { get; private set; }

  /// <summary>Indice de Jaccard sobre os <c>source</c> dos dois rankings (0 a 1).</summary>
  public double Jaccard { get; private set; }

  /// <summary>Posicao (1-based) da fonte top do vetorial no ranking do BM25; nulo se ausente.</summary>
  public int? VectorTopRankInBm25 { get; private set; }

  /// <summary>Posicao (1-based) da fonte top do BM25 no ranking do vetorial; nulo se ausente.</summary>
  public int? Bm25TopRankInVector { get; private set; }

  /// <summary>Voto do autor: <c>vector</c>, <c>bm25</c>, <c>tie</c> ou <c>none</c>. Nulo ate votar.</summary>
  public string? Vote { get; private set; }

  /// <summary>Momento do ultimo voto. Votar de novo sobrescreve.</summary>
  public DateTime? VotedAt { get; private set; }

  private KnowledgeQaComparison() { }

  /// <summary>Monta o comparativo de uma pergunta, ainda sem voto.</summary>
  /// <param name="vector">Lado vetorial.</param>
  /// <param name="bm25">Lado BM25.</param>
  /// <param name="commonSources">Fontes em comum.</param>
  /// <param name="jaccard">Jaccard sobre as fontes.</param>
  /// <param name="vectorTopRankInBm25">Posicao da top vetorial no BM25.</param>
  /// <param name="bm25TopRankInVector">Posicao da top BM25 no vetorial.</param>
  /// <returns>O comparativo.</returns>
  public static KnowledgeQaComparison Create(
    KnowledgeQaComparisonSide vector,
    KnowledgeQaComparisonSide bm25,
    int commonSources,
    double jaccard,
    int? vectorTopRankInBm25,
    int? bm25TopRankInVector)
    => new()
    {
      Vector = vector,
      Bm25 = bm25,
      CommonSources = Math.Max(0, commonSources),
      Jaccard = Math.Clamp(jaccard, 0, 1),
      VectorTopRankInBm25 = vectorTopRankInBm25,
      Bm25TopRankInVector = bm25TopRankInVector,
    };

  /// <summary>Confere se o vencedor informado e um dos aceitos.</summary>
  /// <param name="winner">Valor recebido.</param>
  /// <returns>Verdadeiro quando e <c>vector</c>, <c>bm25</c>, <c>tie</c> ou <c>none</c>.</returns>
  public static bool IsValidWinner(string? winner)
    => winner is not null && Winners.Contains(winner.Trim().ToLowerInvariant());

  /// <summary>Registra (ou sobrescreve) o voto.</summary>
  /// <param name="winner">Vencedor, conferido por <see cref="IsValidWinner"/>.</param>
  /// <param name="at">Momento do voto.</param>
  public void CastVote(string winner, DateTime at)
  {
    if (!IsValidWinner(winner))
      throw new ArgumentException($"Voto invalido: '{winner}'.", nameof(winner));
    Vote = winner.Trim().ToLowerInvariant();
    VotedAt = at;
  }
}

/// <summary>Um metodo de busca dentro do comparativo.</summary>
public class KnowledgeQaComparisonSide
{
  /// <summary>Recuperou fontes e gerou resposta.</summary>
  public const string StatusOk = "ok";

  /// <summary>Rodou, mas nao achou nada.</summary>
  public const string StatusEmpty = "sem-resultado";

  /// <summary>Nao pode rodar (ex.: sem chave de embedding, acervo sem vetor).</summary>
  public const string StatusUnavailable = "indisponivel";

  /// <summary><c>ok</c>, <c>sem-resultado</c> ou <c>indisponivel</c>.</summary>
  public string Status { get; private set; } = default!;

  /// <summary>Motivo quando o lado nao rodou ou nao achou nada.</summary>
  public string? Reason { get; private set; }

  /// <summary>Tempo da recuperacao, em ms.</summary>
  public int ElapsedMs { get; private set; }

  /// <summary>Tempo da geracao da resposta, em ms (0 quando nao gerou).</summary>
  public int GenerationMs { get; private set; }

  /// <summary>Resposta gerada so com as fontes deste lado.</summary>
  public string? Answer { get; private set; }

  /// <summary>Fontes recuperadas, na ordem do ranking. Lista mutavel: o driver nao desserializa readonly.</summary>
  public List<KnowledgeQaComparisonSource> Sources { get; private set; } = [];

  private KnowledgeQaComparisonSide() { }

  /// <summary>Monta um lado do comparativo.</summary>
  /// <param name="status">Status do lado.</param>
  /// <param name="reason">Motivo, quando houver.</param>
  /// <param name="elapsedMs">Tempo da recuperacao.</param>
  /// <param name="generationMs">Tempo da geracao.</param>
  /// <param name="answer">Resposta gerada.</param>
  /// <param name="sources">Fontes recuperadas.</param>
  /// <returns>O lado.</returns>
  public static KnowledgeQaComparisonSide Create(
    string status,
    string? reason,
    int elapsedMs,
    int generationMs,
    string? answer,
    IEnumerable<KnowledgeQaComparisonSource>? sources)
    => new()
    {
      Status = string.IsNullOrWhiteSpace(status) ? StatusUnavailable : status.Trim().ToLowerInvariant(),
      Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
      ElapsedMs = Math.Max(0, elapsedMs),
      GenerationMs = Math.Max(0, generationMs),
      Answer = answer,
      Sources = sources?.ToList() ?? [],
    };
}

/// <summary>Fonte recuperada por um dos metodos.</summary>
public class KnowledgeQaComparisonSource
{
  /// <summary>Titulo exibido.</summary>
  public string Title { get; private set; } = default!;

  /// <summary>Caminho/identificador da fonte; e a chave das metricas de sobreposicao.</summary>
  public string Source { get; private set; } = default!;

  /// <summary>Trecho recuperado.</summary>
  public string Snippet { get; private set; } = default!;

  /// <summary>Score do metodo que a recuperou (escalas diferentes entre os metodos).</summary>
  public double Score { get; private set; }

  private KnowledgeQaComparisonSource() { }

  /// <summary>Monta a fonte.</summary>
  /// <param name="title">Titulo.</param>
  /// <param name="source">Caminho/identificador da fonte.</param>
  /// <param name="snippet">Trecho usado.</param>
  /// <param name="score">Score do metodo que a recuperou.</param>
  /// <returns>A fonte.</returns>
  public static KnowledgeQaComparisonSource Create(string title, string source, string snippet, double score)
    => new()
    {
      Title = title ?? string.Empty,
      Source = source ?? string.Empty,
      Snippet = snippet ?? string.Empty,
      Score = score,
    };
}

/// <summary>
/// Placar agregado do comparativo num recorte (usuario ou projeto). Os tempos medios
/// consideram so os lados que de fato rodaram (status diferente de <c>indisponivel</c>).
/// </summary>
public record KnowledgeQaComparisonStats(
  int TotalComparisons,
  int Voted,
  int VectorWins,
  int Bm25Wins,
  int Ties,
  int None,
  double? AvgVectorMs,
  double? AvgBm25Ms)
{
  /// <summary>Recorte sem nenhum comparativo.</summary>
  public static KnowledgeQaComparisonStats Empty { get; } = new(0, 0, 0, 0, 0, 0, null, null);
}
