using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// RagDiagnostics.AuditEmbeddingsAsync usa .Aggregate (extension,
// nao mockavel). Cobrimos ProbeRetrievalAsync, que normaliza a lista de projetos e
// delega para IRagRetriever (mockavel).
public class KnowledgeOperationsDiagnosticsServiceTests
{
  private readonly IMongoDatabase _db = Substitute.For<IMongoDatabase>();
  private readonly IRagRetriever _retrieval = Substitute.For<IRagRetriever>();
  private readonly IOpenAIConnectionResolver _resolver = Substitute.For<IOpenAIConnectionResolver>();
  private readonly IRagEmbeddingGenerator _embedding = Substitute.For<IRagEmbeddingGenerator>();

  private RagDiagnostics Sut()
    => new(_db, _retrieval, _resolver, _embedding,
        Substitute.For<ILogger<RagDiagnostics>>());

  [Fact]
  public async Task ProbeRetrievalAsync_NormalizesProjectsAndDelegatesToRetrieval()
  {
    var found = new List<KnowledgeSearchResult>
    {
      new("c", 0.5, "s", EKnowledgeLane.ProjectKnowledge, 0.5, 1, new List<string>(), new List<string>(), false)
    };
    _retrieval.SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>())
      .Returns(found);

    var result = await Sut().ProbeRetrievalAsync(
      "orcamento",
      new[] { "Proj", " Proj ", "", "  ", "Outro" },
      topK: 3);

    Assert.Equal("orcamento", result.Query);
    // "Proj" duplicado (case/trim), vazios removidos -> [Proj, Outro].
    Assert.Equal(2, result.Projects.Count);
    Assert.Contains("Proj", result.Projects);
    Assert.Contains("Outro", result.Projects);
    Assert.Same(found, result.Results);

    await _retrieval.Received(1).SearchAsync(
      Arg.Is<KnowledgeSearchRequest>(r => r.Query == "orcamento" && r.TopK == 3 && r.DocumentType == null),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ProbeRetrievalAsync_NullProjects_UsesEmptyList()
  {
    _retrieval.SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>())
      .Returns(new List<KnowledgeSearchResult>());

    var result = await Sut().ProbeRetrievalAsync("q", projects: null);

    Assert.Empty(result.Projects);
    Assert.Empty(result.Results);
  }
}
