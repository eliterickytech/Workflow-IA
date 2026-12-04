namespace PeopleBudget.Orchestrator.RAG.Configuration;

/// <summary>
/// AI provider connection defaults (API key and chat/embedding model names) used by the
/// RAG layer to resolve embeddings and chat completions. Bound from the "Ai" configuration
/// section (for example, the <c>Ai__ApiKey</c> environment variable).
/// </summary>
public class AiSettings
{
  public const string SectionName = "Ai";

  public string ApiKey { get; set; } = default!;

  /// <summary>
  /// Embedding model name. Default text-embedding-3-large, requested at the dimension
  /// declared in <see cref="EmbeddingDimensions.Default"/> (Matryoshka),
  /// which is the dimension of the Atlas vector_index.
  /// </summary>
  public string EmbeddingModel { get; set; } = "text-embedding-3-large";

  public string ChatModel { get; set; } = "gpt-4o-mini";
}
