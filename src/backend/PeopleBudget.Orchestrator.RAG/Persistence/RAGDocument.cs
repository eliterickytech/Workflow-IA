namespace PeopleBudget.Orchestrator.RAG.Persistence;

public class RAGDocument
{
  public Guid Id { get; set; }
  public string Content { get; set; } = default!;
  public string Source { get; set; } = default!;
  public string Category { get; set; } = default!;
  public Dictionary<string, string> Metadata { get; set; } = new();
  public float[] Embedding { get; set; } = Array.Empty<float>();

  /// <summary>
  /// Marks documents persisted without a valid embedding (generation failed after
  /// all retries). Documents flagged here are targeted by the rag-audit --repair flow.
  /// </summary>
  public bool NeedsEmbedding { get; set; }

  public DateTime CreatedAt { get; set; }
}
