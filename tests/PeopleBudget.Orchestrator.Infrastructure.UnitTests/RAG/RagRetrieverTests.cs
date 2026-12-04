using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// RagRetriever: as lanes Code/Memory/Pattern/Playbook batem no Atlas
// ($vectorSearch/.Find via extension) e nao sao mockaveis. Exercitamos a lane
// Documentation (default do request), que so depende de IRagVectorSearch (mockavel),
// cobrindo orquestracao, BoostByStrategy e o rerank do pool de candidatos.
public class KnowledgeRetrievalServiceTests
{
  [Fact]
  public async Task SearchAsync_RankFusionScoreDoesNotReplaceDocumentConfidence()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(ERetrievalStrategy.Exact);
    SetupRag(new RAGSearchResult("documento", 0.016, "doc.md", new() { ["confidence"] = "0.86", ["searchType"] = "rankFusion" }));
    var result = Assert.Single(await Sut().SearchAsync(DocRequest()));
    Assert.Equal(0.86, result.Confidence);
    Assert.Equal(0.016, result.Score);
  }
  private readonly IRagVectorSearch _rag = Substitute.For<IRagVectorSearch>();
  private readonly IMongoDatabase _db = Substitute.For<IMongoDatabase>();
  private readonly IRagQueryClassifier _classifier = Substitute.For<IRagQueryClassifier>();
  private readonly IRagReranker _reranker = Substitute.For<IRagReranker>();
  private readonly IRagEmbeddingGenerator _embedding = Substitute.For<IRagEmbeddingGenerator>();

  /// <summary>
  /// Default de toda a classe: o rerank nao reordena nada. Roda no construtor, antes do corpo
  /// do teste, para que quem precisar de outra ordem sobrescreva o stub sem ser desfeito.
  ///
  /// <para>Sem esse default o dublê devolveria colecao vazia, e todo teste de mapeamento
  /// falharia por um motivo que nao tem nada a ver com o que ele afirma.</para>
  /// </summary>
  public KnowledgeRetrievalServiceTests()
    => PassthroughRerank();

  /// <summary>Rerank que devolve o pool como veio, cortado no TopK: isola o teste do modelo.</summary>
  private void PassthroughRerank()
    => _reranker.RerankAsync(
        Arg.Any<string>(), Arg.Any<IReadOnlyList<KnowledgeSearchResult>>(),
        Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(call => Task.FromResult<IReadOnlyList<KnowledgeSearchResult>>(
        call.Arg<IReadOnlyList<KnowledgeSearchResult>>().Take(call.ArgAt<int>(2)).ToList()));

  private RagRetriever Sut(RagRankingSettings? ranking = null)
  {
    // Embedding vazio -> lanes vetoriais curto-circuitam, sem rede.
    _embedding.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(Array.Empty<float>());

    return new RagRetriever(
      _rag,
      _db,
      _embedding,
      _classifier,
      _reranker,
      Options.Create(new RagMemorySettings()),
      Options.Create(ranking ?? new RagRankingSettings()),
      Substitute.For<IHostEnvironment>(),
      Substitute.For<ILogger<RagRetriever>>());
  }

  private void SetupRag(params RAGSearchResult[] results)
    => _rag.SearchAsync(
        Arg.Any<string>(), Arg.Any<ERAGDocumentType?>(), Arg.Any<int>(),
        Arg.Any<CancellationToken>(), Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<string>?>())
      .Returns(results.ToList());

  private static KnowledgeSearchRequest DocRequest(string query = "orcamento")
    => new(query, new[] { "proj" }); // DocumentType default = Documentation

  /// <summary>
  /// Um resultado so nao tem o que reordenar: o rerank e pulado e o mapeamento sai intacto.
  /// </summary>
  [Fact]
  public async Task SearchAsync_ResultadoUnico_MapeiaSemChamarRerank()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Exact);
    SetupRag(new RAGSearchResult("conteudo", 0.9, "src/doc.md"));

    var results = await Sut().SearchAsync(DocRequest());

    var hit = Assert.Single(results);
    Assert.Equal("conteudo", hit.Content);
    Assert.Equal("src/doc.md", hit.Source);
    Assert.Equal(EKnowledgeLane.ProjectKnowledge, hit.Lane);
    Assert.Equal(0.9, hit.Score);
  }

  /// <summary>
  /// A ordem final e a que o rerank devolve, e nao a do score da busca. E o ponto do rerank:
  /// score alto mede semelhanca, nao se o trecho responde a pergunta.
  /// </summary>
  [Fact]
  public async Task SearchAsync_OrdemFinal_EADoRerank_NaoADoScore()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Exact);
    SetupRag(
      new RAGSearchResult("primeiro por score", 0.9, "src/alto.md"),
      new RAGSearchResult("responde de fato", 0.2, "src/baixo.md"));

    _reranker.RerankAsync(
        Arg.Any<string>(), Arg.Any<IReadOnlyList<KnowledgeSearchResult>>(),
        Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(call =>
      {
        var pool = call.Arg<IReadOnlyList<KnowledgeSearchResult>>();
        return Task.FromResult<IReadOnlyList<KnowledgeSearchResult>>(
          pool.Reverse().ToList());
      });

    var results = await Sut().SearchAsync(DocRequest());

    Assert.Equal("src/baixo.md", results[0].Source);
  }

  /// <summary>
  /// O pool que chega ao rerank e MAIOR que o TopK pedido. Reordenar uma lista ja cortada em
  /// TopK nao promove nada de fora dela — seria trocar a ordem do que ja tinha sido escolhido.
  /// </summary>
  [Fact]
  public async Task SearchAsync_PoolDoRerank_EMaiorQueOTopKPedido()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Exact);
    SetupRag(Enumerable
      .Range(0, 12)
      .Select(index => new RAGSearchResult($"doc {index}", 0.9 - (index * 0.01), $"src/{index}.md"))
      .ToArray());

    var settings = new RagRankingSettings();
    var results = await Sut().SearchAsync(DocRequest() with { TopK = 3 });

    Assert.Equal(3, results.Count);
    await _reranker.Received(1).RerankAsync(
      Arg.Any<string>(),
      Arg.Is<IReadOnlyList<KnowledgeSearchResult>>(pool => pool.Count > 3),
      3,
      Arg.Any<string?>(),
      Arg.Any<CancellationToken>());
    Assert.True(settings.RerankCandidatePool > 3);
  }

  /// <summary>
  /// Com o rerank desligado a busca devolve exatamente o TopK pela ordem de score, sem chamar
  /// modelo nenhum — e o baseline de comparacao.
  /// </summary>
  [Fact]
  public async Task SearchAsync_RerankDesligado_NaoChamaModelo()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Exact);
    SetupRag(
      new RAGSearchResult("a", 0.9, "src/a.md"),
      new RAGSearchResult("b", 0.5, "src/b.md"));

    var results = await Sut(new RagRankingSettings { RerankEnabled = false })
      .SearchAsync(DocRequest() with { TopK = 1 });

    Assert.Equal("src/a.md", Assert.Single(results).Source);
    await _reranker.DidNotReceiveWithAnyArgs().RerankAsync(
      default!, default!, default, default, default);
  }

  [Fact]
  public async Task SearchAsync_NoDocuments_ReturnsEmpty()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Exact);
    SetupRag();

    var results = await Sut().SearchAsync(DocRequest());

    Assert.Empty(results);
  }

  [Fact]
  public async Task SearchAsync_SemanticStrategy_ScalesScoreByConfidence()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Semantic);
    // Score 0.9 -> confidence Clamp(0.9)=0.9 -> boost 0.81.
    SetupRag(new RAGSearchResult("conteudo", 0.9, "src/doc.md"));

    var results = await Sut().SearchAsync(DocRequest());

    var hit = Assert.Single(results);
    Assert.Equal(0.81, hit.Score, 3);
  }

  [Fact]
  public async Task SearchAsync_HybridStrategy_KeepsScoreWhenNotHumanApproved()
  {
    _classifier.ClassifyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(ERetrievalStrategy.Hybrid);
    SetupRag(new RAGSearchResult("conteudo", 0.9, "src/doc.md"));

    var results = await Sut().SearchAsync(DocRequest());

    var hit = Assert.Single(results);
    Assert.Equal(0.9, hit.Score);
  }
}
