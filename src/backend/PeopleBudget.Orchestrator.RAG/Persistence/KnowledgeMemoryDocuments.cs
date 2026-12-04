namespace PeopleBudget.Orchestrator.RAG.Persistence;

public abstract class KnowledgeMemoryDocumentBase
{
  public Guid Id { get; set; }
  public string Title { get; set; } = default!;
  public string Content { get; set; } = default!;
  public List<string> ProjectScope { get; set; } = new();
  public List<string> ModuleScope { get; set; } = new();
  public double Confidence { get; set; }
  public DateTime CreatedAt { get; set; }

  /// <summary>Set when the document is refreshed by dedup-by-embedding or curation.</summary>
  public DateTime? UpdatedAt { get; set; }

  public DateTime FreshUntil { get; set; }
  public bool HumanApproved { get; set; }

  /// <summary>Soft-delete flag set by curation. Discarded documents are ignored by retrieval.</summary>
  public bool Discarded { get; set; }

  public Dictionary<string, string> Metadata { get; set; } = new();
  public float[] Embedding { get; set; } = Array.Empty<float>();
}

public class ExecutionMemoryDocument : KnowledgeMemoryDocumentBase
{
  public Guid ExecutionId { get; set; }
  public Guid WorkflowId { get; set; }
  public string Activity { get; set; } = default!;
  public string Status { get; set; } = default!;
  public List<string> Agents { get; set; } = new();
  public List<string> ChangedFiles { get; set; } = new();
  public bool BuildSucceeded { get; set; }
  public bool TestsSucceeded { get; set; }
  public string? ApprovalFeedback { get; set; }
  public string? FailureReason { get; set; }
}

