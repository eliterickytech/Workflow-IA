using Microsoft.Extensions.Caching.Distributed;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Cobre a orquestracao do embedding service com o resolver mockado. A chamada real ao
/// Azure/OpenAI e externa e fica fora do unit test; cobrimos os ramos de curto-circuito
/// (sem conexao / lista vazia), que nao constroem o IEmbeddingGenerator nem tocam o cache.
/// </summary>
public class EmbeddingGeneratorServiceTests
{
  private readonly IOpenAIConnectionResolver _resolver = Substitute.For<IOpenAIConnectionResolver>();
  private readonly IDistributedCache _cache = Substitute.For<IDistributedCache>();

  private OpenAIEmbeddingGenerator NewService() => new(_resolver, _cache);

  [Fact]
  public async Task GenerateEmbeddingAsync_WhenNoConnection_ReturnsEmptyVector()
  {
    _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns((ResolvedOpenAIConnection?)null);

    var result = await NewService().GenerateEmbeddingAsync("qualquer texto");

    Assert.Empty(result);
  }

  [Fact]
  public async Task GenerateEmbeddingsAsync_WhenEmptyInput_ReturnsEmptyListWithoutResolving()
  {
    var result = await NewService().GenerateEmbeddingsAsync(Array.Empty<string>());

    Assert.Empty(result);
    await _resolver.DidNotReceive().ResolveAsync(Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GenerateEmbeddingsAsync_WhenNoConnection_ReturnsOneEmptyVectorPerText()
  {
    _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns((ResolvedOpenAIConnection?)null);
    var texts = new[] { "a", "b", "c" };

    var result = await NewService().GenerateEmbeddingsAsync(texts);

    Assert.Equal(3, result.Count);
    Assert.All(result, v => Assert.Empty(v));
  }

  /// <summary>
  /// A dimensao e contrato entre tres partes: a query, o documento gravado e o
  /// <c>numDimensions</c> do vector_index no Atlas. Mudar aqui sem recriar o indice deixa a
  /// busca vetorial muda — e <c>numDimensions</c> e imutavel, entao o indice tem que ser
  /// dropado e criado de novo. Este teste existe para a mudanca ser deliberada.
  /// </summary>
  [Fact]
  public void ExpectedDimensions_Is1024()
  {
    Assert.Equal(1024, EmbeddingDimensions.Default);
  }
}
