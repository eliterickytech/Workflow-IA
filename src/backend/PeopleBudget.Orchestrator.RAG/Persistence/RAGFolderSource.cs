namespace PeopleBudget.Orchestrator.RAG.Persistence;

public class RAGFolderSource
{
  public Guid Id { get; set; }
  public string Path { get; set; } = default!;
  public string Category { get; set; } = default!;
  public string Description { get; set; } = default!;
  public string? ProjectSlug { get; set; }
  public string? ProjectId { get; set; }
  public bool IsShared { get; set; }
  public bool Recursive { get; set; }
  public List<string> Extensions { get; set; } = new();

  /// <summary>
  /// Optional simple glob patterns (* and ?) applied on top of Extensions. When
  /// non-empty, only files matching at least one pattern are indexed. Patterns
  /// without a path separator match the file name (e.g. "*lessons-learned*.md");
  /// patterns with "/" match the path relative to the source folder.
  /// </summary>
  public List<string> IncludePatterns { get; set; } = new();

  /// <summary>
  /// Optional simple glob patterns (* and ?) that exclude files from indexing even
  /// when they match Extensions/IncludePatterns (e.g. "*.csv").
  /// </summary>
  public List<string> ExcludePatterns { get; set; } = new();

  public DateTime CreatedAt { get; set; }
}
