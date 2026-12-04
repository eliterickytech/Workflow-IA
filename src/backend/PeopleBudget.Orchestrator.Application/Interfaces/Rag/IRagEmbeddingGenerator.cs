using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Generates dense embedding vectors for RAG indexing and retrieval, abstracting the
/// concrete embedding provider away from indexers, distillers and retrieval services.
/// </summary>
public interface IRagEmbeddingGenerator
{
  /// <summary>
  /// Gets the number of dimensions every generated embedding is expected to have,
  /// matching the vector indexes used by the retrieval pipeline.
  /// </summary>
  int ExpectedDimensions { get; }

  /// <summary>
  /// Generates the embedding vector for a single text. Implementations return an
  /// empty array when no embedding connection can be resolved.
  /// </summary>
  /// <param name="text">Text to embed.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The embedding vector, or an empty array when unavailable.</returns>
  Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct = default);

  /// <summary>
  /// Generates the embedding vectors for a batch of texts, preserving the input order.
  /// Implementations return one empty array per text when no embedding connection can
  /// be resolved.
  /// </summary>
  /// <param name="texts">Texts to embed.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>One embedding vector per input text.</returns>
  Task<IReadOnlyList<float[]>> GenerateEmbeddingsAsync(
    IReadOnlyList<string> texts,
    CancellationToken ct = default);
}
