using System.Collections.Concurrent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using OpenAI;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Embeddings;

/// <summary>
/// Default <see cref="IRagEmbeddingGenerator"/> implementation backed by an
/// <see cref="IEmbeddingGenerator{TInput, TEmbedding}"/> (Microsoft.Extensions.AI)
/// over the OpenAI embeddings API. The connection is resolved per user via
/// <see cref="IOpenAIConnectionResolver"/>, and each resolved connection gets a
/// generator wrapped with the telemetry and distributed-cache middleware pipeline
/// so repeated embeddings are served from cache and every call is traced.
/// </summary>
public class OpenAIEmbeddingGenerator : IRagEmbeddingGenerator
{
  /// <summary>
  /// Dimensao dos vetores, resolvida por <see cref="EmbeddingDimensions"/> — fonte unica
  /// compartilhada com o indexador, o diagnostico e o avaliador.
  ///
  /// <para>Deixou de ser constante DESTE servico para que a dimensao nao ficasse amarrada ao
  /// provedor: enquanto ela morava aqui, os demais pontos a alcancavam pelo nome desta classe,
  /// e duas implementacoes de <see cref="IRagEmbeddingGenerator"/> com dimensoes diferentes nao
  /// podiam coexistir — exatamente o cenario de comparar um modelo local com o remoto.</para>
  /// </summary>
  public int ExpectedDimensions => EmbeddingDimensions.Default;

  private static readonly EmbeddingGenerationOptions DefaultOptions = new()
  {
    Dimensions = EmbeddingDimensions.Default
  };

  private readonly IOpenAIConnectionResolver _connectionResolver;
  private readonly IDistributedCache _cache;

  private readonly ConcurrentDictionary<string, IEmbeddingGenerator<string, Embedding<float>>> _generators = new();

  public OpenAIEmbeddingGenerator(
    IOpenAIConnectionResolver connectionResolver,
    IDistributedCache cache)
  {
    _connectionResolver = connectionResolver;
    _cache = cache;
  }

  /// <inheritdoc />
  int IRagEmbeddingGenerator.ExpectedDimensions => ExpectedDimensions;

  /// <inheritdoc />
  public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct = default)
  {
    var generator = await ResolveGeneratorAsync(ct);
    if (generator is null)
      return Array.Empty<float>();

    var result = await generator.GenerateAsync([text], DefaultOptions, ct);
    return result[0].Vector.ToArray();
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<float[]>> GenerateEmbeddingsAsync(
    IReadOnlyList<string> texts,
    CancellationToken ct = default)
  {
    if (texts.Count == 0)
      return Array.Empty<float[]>();

    var generator = await ResolveGeneratorAsync(ct);
    if (generator is null)
      return texts.Select(_ => Array.Empty<float>()).ToList();

    var result = await generator.GenerateAsync(texts, DefaultOptions, ct);
    return result.Select(embedding => embedding.Vector.ToArray()).ToList();
  }

  /// <summary>
  /// Resolves the per-user connection and returns the cached, pipeline-wrapped
  /// embedding generator for it, or <c>null</c> when no connection is available.
  /// </summary>
  private async Task<IEmbeddingGenerator<string, Embedding<float>>?> ResolveGeneratorAsync(
    CancellationToken ct)
  {
    var connection = await _connectionResolver.ResolveAsync(ct);
    if (connection is null)
      return null;

    var key = $"{connection.EmbeddingModel}|{connection.ApiKey}";
    return _generators.GetOrAdd(key, _ => BuildGenerator(connection));
  }

  private IEmbeddingGenerator<string, Embedding<float>> BuildGenerator(ResolvedOpenAIConnection connection)
    => new OpenAIClient(connection.ApiKey)
      .GetEmbeddingClient(connection.EmbeddingModel)
      .AsIEmbeddingGenerator()
      .AsBuilder()
      .UseDistributedCache(_cache)
      .UseOpenTelemetry()
      .Build();
}
