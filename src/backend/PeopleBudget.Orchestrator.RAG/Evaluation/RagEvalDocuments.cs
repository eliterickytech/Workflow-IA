namespace PeopleBudget.Orchestrator.RAG.Evaluation;

/// <summary>
/// Curated golden-set question stored in rag_eval_questions (RIC-47).
/// </summary>
public class RagEvalQuestionDocument
{
  public Guid Id { get; set; }
  public string Question { get; set; } = default!;

  /// <summary>Relative paths accepted as a hit (matched by contains/endsWith on the result source).</summary>
  public List<string> ExpectedSources { get; set; } = new();

  public string Category { get; set; } = default!;
  public List<string> ProjectScope { get; set; } = new();

  /// <summary>Optional lane restriction ("documentation", "code", "memory", "solution_pattern", "playbook").</summary>
  public string? Lane { get; set; }

  public DateTime CreatedAt { get; set; }
  public bool Active { get; set; }
}

/// <summary>
/// Persisted golden-set evaluation run stored in rag_eval_runs (RIC-47).
/// </summary>
public class RagEvalRunDocument
{
  public Guid Id { get; set; }
  public DateTime RunAt { get; set; }
  public string? GitSha { get; set; }
  public Dictionary<string, string> ConfigSnapshot { get; set; } = new();
  public RagEvalRunTotals Totals { get; set; } = new();
  public List<RagEvalQuestionRunResult> PerQuestion { get; set; } = new();
}

/// <summary>
/// Aggregated metrics of an evaluation run.
/// </summary>
public class RagEvalRunTotals
{
  public int Questions { get; set; }
  public int HitAt1 { get; set; }
  public int HitAt3 { get; set; }
  public int HitAt5 { get; set; }
  public double Mrr { get; set; }
}

/// <summary>
/// Per-question result embedded in an evaluation run.
/// </summary>
public class RagEvalQuestionRunResult
{
  public Guid QuestionId { get; set; }

  /// <summary>1-based rank of the first expected source, or null when no result matched.</summary>
  public int? Rank { get; set; }

  public List<string> TopSources { get; set; } = new();
  public string SearchPath { get; set; } = default!;
}

/// <summary>
/// Rodada do comparativo Vetorial x BM25 sobre o conjunto de referencia, em
/// <c>rag_eval_compare_runs</c>. Colecao propria, e nao <c>rag_eval_runs</c>: o
/// <see cref="RagEvaluator"/> le a rodada mais recente de la para calcular a regressao do MRR,
/// e uma rodada de comparativo misturada viraria a "anterior" errada.
/// </summary>
public class RagEvalCompareRunDocument
{
  /// <summary>Modo gravado em toda rodada desta colecao.</summary>
  public const string CompareMode = "compare-vector-bm25";

  public Guid Id { get; set; }
  public string Mode { get; set; } = CompareMode;
  public DateTime RunAt { get; set; }
  public int TopK { get; set; }
  public int Questions { get; set; }
  public RagEvalCompareMethodTotals Vector { get; set; } = new();
  public RagEvalCompareMethodTotals Bm25 { get; set; } = new();
  public List<RagEvalCompareQuestionResult> PerQuestion { get; set; } = new();
}

/// <summary>Metricas de um metodo na rodada do comparativo.</summary>
public class RagEvalCompareMethodTotals
{
  public string Method { get; set; } = default!;
  public string Status { get; set; } = default!;
  public string? Reason { get; set; }
  public int Evaluated { get; set; }
  public int Unavailable { get; set; }
  public int? HitAt1 { get; set; }
  public int? HitAt3 { get; set; }
  public int? HitAt5 { get; set; }
  public double? Mrr { get; set; }
  public double? AvgMs { get; set; }
  public int? ExclusiveWins { get; set; }
}

/// <summary>Resultado de uma pergunta na rodada do comparativo.</summary>
public class RagEvalCompareQuestionResult
{
  public Guid QuestionId { get; set; }
  public string Question { get; set; } = default!;
  public string VectorStatus { get; set; } = default!;
  public string? VectorReason { get; set; }
  public int? VectorRank { get; set; }
  public int VectorMs { get; set; }
  public string Bm25Status { get; set; } = default!;
  public int? Bm25Rank { get; set; }
  public int Bm25Ms { get; set; }
}
