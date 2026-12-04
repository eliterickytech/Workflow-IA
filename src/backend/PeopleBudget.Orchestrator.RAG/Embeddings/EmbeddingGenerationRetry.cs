using Microsoft.Extensions.Logging;

namespace PeopleBudget.Orchestrator.RAG.Embeddings;

/// <summary>
/// Shared retry policy for embedding generation: one initial attempt plus three
/// retries with exponential backoff (1s, 2s, 4s) for transient failures. An empty
/// vector (no embedding connection resolved) is returned immediately without retrying,
/// so callers can flag the document with needsEmbedding instead of silently persisting
/// an unusable embedding.
/// </summary>
public static class EmbeddingGenerationRetry
{
  private static readonly TimeSpan[] BackoffDelays =
  {
    TimeSpan.FromSeconds(1),
    TimeSpan.FromSeconds(2),
    TimeSpan.FromSeconds(4)
  };

  /// <summary>
  /// Executes <paramref name="generate"/> with retry/backoff on exceptions.
  /// </summary>
  /// <param name="generate">Delegate that produces the embedding vector.</param>
  /// <param name="logger">Logger used to report retry attempts and final failure.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The generated embedding, or an empty array when every attempt failed.</returns>
  public static async Task<float[]> ExecuteAsync(
    Func<CancellationToken, Task<float[]>> generate,
    ILogger logger,
    CancellationToken ct)
  {
    var embedding = await ExecuteAsync<float[]>(generate, logger, ct);
    if (embedding is null)
      return Array.Empty<float>();

    if (embedding.Length == 0)
      logger.LogWarning(
        "Embedding generation returned an empty vector (no embedding connection available). Document will be flagged with needsEmbedding.");

    return embedding;
  }

  /// <summary>
  /// Generic retry core: retries <paramref name="generate"/> on exceptions using
  /// the exponential backoff schedule.
  /// </summary>
  /// <typeparam name="TResult">Type produced by the generation delegate.</typeparam>
  /// <param name="generate">Delegate to execute.</param>
  /// <param name="logger">Logger used to report retry attempts and final failure.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The generated value, or null when every attempt failed.</returns>
  public static async Task<TResult?> ExecuteAsync<TResult>(
    Func<CancellationToken, Task<TResult>> generate,
    ILogger logger,
    CancellationToken ct)
    where TResult : class
  {
    for (var attempt = 0; ; attempt++)
    {
      try
      {
        return await generate(ct);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        if (attempt >= BackoffDelays.Length)
        {
          logger.LogWarning(
            ex,
            "Embedding generation failed after {Attempts} attempts. Document will be flagged with needsEmbedding.",
            attempt + 1);
          return null;
        }

        logger.LogInformation(
          ex,
          "Embedding generation failed (attempt {Attempt}). Retrying in {Delay}s.",
          attempt + 1,
          BackoffDelays[attempt].TotalSeconds);
      }

      await Task.Delay(BackoffDelays[attempt], ct);
    }
  }
}
