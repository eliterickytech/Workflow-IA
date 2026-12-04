using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// HybridSearchExecutor.ExecuteAsync: os ramos que dependem do Atlas ($vectorSearch/
// $rankFusion via .Aggregate extension) nao sao mockaveis; aqui cobrimos os guard
// clauses de curto-circuito (vetor/consulta vazios) e os defaults do request record.
public class HybridSearchExecutorTests
{
  [Fact]
  public void FuseRanks_CombinesBothRankingsAndKeepsEvidenceOfTheSearchPath()
  {
    var common = new BsonDocument { { "_id", "common" }, { "content", "shared" } };
    var vectorOnly = new BsonDocument("_id", "vector");
    var lexicalOnly = new BsonDocument("_id", "lexical");
    var request = Request([0.1f], "query") with { VectorWeight = 0.5, LexicalWeight = 0.5 };
    var results = HybridSearchExecutor.FuseRanks([vectorOnly, common], [lexicalOnly, common], request);
    Assert.Equal("common", results[0]["_id"].AsString);
    Assert.Equal(1.0 / 62, results[0]["score"].ToDouble(), 8);
    Assert.All(results, d => Assert.Equal("client-rank-fusion", d["retrievalPath"].AsString));
    Assert.False(common.Contains("score"));
    var degraded = HybridSearchExecutor.FuseRanks([common], [], request);
    Assert.Equal("vector-only-degraded", degraded[0]["retrievalPath"].AsString);
  }
  private static HybridSearchExecutor.HybridSearchRequest Request(float[] vector, string query)
    => new(
      VectorIndexName: "vector_index",
      SearchIndexName: "search_index",
      EmbeddingPath: "embedding",
      Query: query,
      QueryVector: vector,
      LexicalFieldPaths: new[] { "content" },
      VectorFilter: null,
      TopK: 5);

  /// <summary>
  /// Sem vetor a busca vai para o indice invertido, nao para o vazio (RIC-227).
  ///
  /// <para>A guarda de entrada exigia vetor para QUALQUER caminho, entao quem nao tem chave de
  /// embedding recebia lista vazia e a chamada caia no fallback por <c>$regex</c> — substring,
  /// sem ranking, sem stemming. O ramo lexical do <c>$rankFusion</c> ja existia e era
  /// inalcancavel.</para>
  ///
  /// <para>Aqui so da para afirmar que a colecao E consultada: o estagio do Atlas nao e
  /// mockavel, entao a agregacao falha no substituto e o catch devolve vazio.</para>
  /// </summary>
  [Fact]
  public async Task ExecuteAsync_WithEmptyQueryVector_StillQueriesTheLexicalIndex()
  {
    var collection = Substitute.For<IMongoCollection<BsonDocument>>();

    await HybridSearchExecutor.ExecuteAsync(
      collection, Request(Array.Empty<float>(), "some query"));

    Assert.NotEmpty(collection.ReceivedCalls());
  }

  /// <summary>Sem texto nao ha o que buscar em indice invertido — esse curto-circuito fica.</summary>
  [Fact]
  public async Task ExecuteAsync_WithEmptyQueryVectorAndBlankQuery_ShortCircuits()
  {
    var collection = Substitute.For<IMongoCollection<BsonDocument>>();

    var result = await HybridSearchExecutor.ExecuteAsync(
      collection, Request(Array.Empty<float>(), "   "));

    Assert.Empty(result);
    Assert.Empty(collection.ReceivedCalls());
  }

  [Fact]
  public async Task ExecuteAsync_WithBlankQuery_ReturnsEmpty()
  {
    var collection = Substitute.For<IMongoCollection<BsonDocument>>();

    var result = await HybridSearchExecutor.ExecuteAsync(
      collection, Request(new[] { 0.1f }, "   "));

    Assert.Empty(result);
  }

  [Fact]
  public void HybridSearchRequest_HasExpectedWeightDefaults()
  {
    var request = Request(new[] { 0.1f }, "q");

    Assert.Equal(0.7, request.VectorWeight);
    Assert.Equal(0.3, request.LexicalWeight);
    Assert.Equal(20, request.CandidateMultiplier);
    Assert.Equal("vector_index", request.VectorIndexName);
    Assert.Equal("search_index", request.SearchIndexName);
    Assert.Equal("embedding", request.EmbeddingPath);
    Assert.Equal(5, request.TopK);
    Assert.Null(request.VectorFilter);
  }

  [Fact]
  public void HybridSearchRequest_AcceptsCustomWeights()
  {
    var request = Request(new[] { 0.1f }, "q") with { VectorWeight = 0.5, LexicalWeight = 0.5, CandidateMultiplier = 3 };

    Assert.Equal(0.5, request.VectorWeight);
    Assert.Equal(0.5, request.LexicalWeight);
    Assert.Equal(3, request.CandidateMultiplier);
  }
}
