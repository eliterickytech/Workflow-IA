namespace PeopleBudget.Orchestrator.RAG.Configuration;

public class RagMemorySettings
{
  public const string SectionName = "KnowledgeMemory";

  public int TopKMultiplier { get; set; } = 3;
  public int MaxCollectionScan { get; set; } = 200;
  public int MaxEvaluatorDocuments { get; set; } = 3;
  public bool EnableEvaluator { get; set; } = true;
  public double MinAcceptableScore { get; set; } = 0.58;
  public double MinEvaluatorScore { get; set; } = 0.55;
  public int EpisodicFreshnessDays { get; set; } = 45;

  /// <summary>Cosine similarity above which a new reusable memory updates the existing document instead of inserting.</summary>
  public double DedupSimilarityThreshold { get; set; } = 0.92;

  /// <summary>Maximum candidate documents loaded per dedup lookup.</summary>
  public int DedupMaxCandidates { get; set; } = 200;
}
