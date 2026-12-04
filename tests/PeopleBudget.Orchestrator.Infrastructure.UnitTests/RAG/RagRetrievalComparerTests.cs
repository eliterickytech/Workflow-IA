using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Comparativo Vetorial x BM25. O Atlas nao existe no teste: a busca e substituida por um
/// duble que registra cada requisicao recebida, o que permite provar que o lado vetorial
/// sem embedding NAO cai no BM25 (o executor trataria vetor vazio como busca lexical).
/// </summary>
public class RagRetrievalComparerTests
{
  private readonly IRagEmbeddingGenerator _embedding = Substitute.For<IRagEmbeddingGenerator>();
  private readonly IRagProjectScopeResolver _scope = Substitute.For<IRagProjectScopeResolver>();

  public RagRetrievalComparerTests()
  {
    _scope.ResolveAsync(Arg.Any<IReadOnlyCollection<string>?>(), Arg.Any<CancellationToken>())
      .Returns(new RagProjectScope(false, [Guid.NewGuid()], ["workflowai"]));
  }

  private sealed class FakeComparer : RagRetrievalComparer
  {
    public List<HybridSearchExecutor.HybridSearchRequest> Requests { get; } = [];
    public IReadOnlyList<BsonDocument> VectorDocs { get; init; } = [];
    public IReadOnlyList<BsonDocument> LexicalDocs { get; init; } = [];
    public bool CorpusHasVectors { get; init; } = true;

    public FakeComparer(IRagEmbeddingGenerator embedding, IRagProjectScopeResolver scope)
      : base(Substitute.For<IMongoDatabase>(), embedding, scope, NullLogger<RagRetrievalComparer>.Instance) { }

    protected override Task<IReadOnlyList<BsonDocument>> SearchAsync(
      HybridSearchExecutor.HybridSearchRequest request, CancellationToken ct)
    {
      lock (Requests) Requests.Add(request);
      return Task.FromResult(request.QueryVector.Length > 0 ? VectorDocs : LexicalDocs);
    }

    protected override Task<bool> HasVectorizedDocumentsAsync(BsonDocument? scopeFilter, CancellationToken ct)
      => Task.FromResult(CorpusHasVectors);
  }

  private static BsonDocument Doc(string source, double score)
    => new() { { "_id", Guid.NewGuid().ToString() }, { "source", source }, { "content", "trecho de " + source }, { "score", score } };

  [Fact]
  public async Task SemEmbedding_LadoVetorialIndisponivel_ENaoCaiNoBm25()
  {
    _embedding.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<float>());
    var comparer = new FakeComparer(_embedding, _scope) { LexicalDocs = [Doc("docs/a.md", 3.2)] };

    var result = await comparer.CompareAsync("como funciona o ciclo?", null, 6);

    Assert.Equal("indisponivel", result.Vector.Status);
    Assert.Equal(RagRetrievalComparer.ReasonNoEmbeddingKey, result.Vector.Reason);
    Assert.Empty(result.Vector.Hits);
    Assert.Equal("ok", result.Bm25.Status);
    var only = Assert.Single(comparer.Requests);
    Assert.Empty(only.QueryVector);
    Assert.False(only.VectorOnly);
  }

  [Fact]
  public async Task ComEmbedding_RodaVectorOnlyEBm25NoMesmoEscopo()
  {
    _embedding.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new[] { 0.1f, 0.2f });
    var comparer = new FakeComparer(_embedding, _scope)
    {
      VectorDocs = [Doc("docs/a.md", 0.91), Doc("docs/b.md", 0.80)],
      LexicalDocs = [Doc("docs/b.md", 5.1), Doc("docs/c.md", 4.0)],
    };

    var result = await comparer.CompareAsync("pergunta", null, 6);

    Assert.Equal("ok", result.Vector.Status);
    Assert.Equal("ok", result.Bm25.Status);
    Assert.Equal(2, comparer.Requests.Count);
    var vector = Assert.Single(comparer.Requests, r => r.VectorOnly);
    Assert.NotEmpty(vector.QueryVector);
    Assert.All(comparer.Requests, r => Assert.Equal(6, r.TopK));
    Assert.All(comparer.Requests, r =>
      Assert.Contains("workflowai", r.VectorFilter!["metadata.projectScope"]["$in"].AsBsonArray.Select(v => v.AsString)));
    Assert.Equal(1, result.Metrics.CommonSources);
    Assert.Null(result.Metrics.VectorTopRankInBm25);
    Assert.Equal(2, result.Metrics.Bm25TopRankInVector);
  }

  [Fact]
  public async Task VetorialVazioEmAcervoSemVetor_IndisponivelComMotivo()
  {
    _embedding.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new[] { 0.1f });
    var comparer = new FakeComparer(_embedding, _scope) { CorpusHasVectors = false };

    var result = await comparer.CompareAsync("pergunta", null, 6);

    Assert.Equal("indisponivel", result.Vector.Status);
    Assert.Equal(RagRetrievalComparer.ReasonCorpusWithoutVectors, result.Vector.Reason);
    Assert.Equal("sem-resultado", result.Bm25.Status);
  }

  [Fact]
  public async Task VetorialVazioComAcervoVetorizado_SemResultado()
  {
    _embedding.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new[] { 0.1f });
    var comparer = new FakeComparer(_embedding, _scope) { CorpusHasVectors = true };

    var result = await comparer.CompareAsync("pergunta", null, 6);

    Assert.Equal("sem-resultado", result.Vector.Status);
  }

  [Fact]
  public void Metricas_SobreposicaoJaccardEPosicoes()
  {
    var metrics = RetrievalComparisonMetrics.Compute(
      ["docs/A.md", "docs/b.md", "docs/c.md", "docs/b.md"],
      ["docs\\c.md", "docs/a.md", "docs/d.md"]);

    Assert.Equal(2, metrics.CommonSources);
    Assert.Equal(0.5, metrics.Jaccard);
    Assert.Equal(2, metrics.VectorTopRankInBm25);
    Assert.Equal(3, metrics.Bm25TopRankInVector);
  }

  [Fact]
  public void Metricas_LadoVazio_ZeroENulo()
  {
    var metrics = RetrievalComparisonMetrics.Compute([], ["docs/a.md"]);

    Assert.Equal(0, metrics.CommonSources);
    Assert.Equal(0, metrics.Jaccard);
    Assert.Null(metrics.VectorTopRankInBm25);
    Assert.Null(metrics.Bm25TopRankInVector);
  }
}
