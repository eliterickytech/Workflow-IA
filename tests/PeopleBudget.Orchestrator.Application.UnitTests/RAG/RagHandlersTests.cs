using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Commands.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.UnitTests.RAG;

// Cobre o comando de indexacao (RAG) e a query de busca (retrieval hibrido).
// O indexador e o servico de retrieval sao mockados; o teste confirma que os
// argumentos sao repassados e que o resultado do servico e mapeado no DTO.
public class RagHandlersTests
{
  [Fact]
  public async Task IndexDocument_PassesArgsAndReturnsId()
  {
    var indexer = Substitute.For<IDocumentIndexer>();
    var docId = Guid.NewGuid();
    indexer.IndexAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<Dictionary<string, string>?>(), Arg.Any<ERAGDocumentType>(), Arg.Any<CancellationToken>())
      .Returns(docId);
    var handler = new IndexDocumentCommandHandler(indexer);
    var meta = new Dictionary<string, string> { ["k"] = "v" };
    var req = new IndexDocumentRequest("conteudo", "fonte", "categoria", meta, ERAGDocumentType.Memory);

    var res = await handler.Handle(new IndexDocumentCommand(req), CancellationToken.None);

    Assert.Equal(docId.ToString(), res.DocumentId);
    await indexer.Received(1).IndexAsync(
      "conteudo", "fonte", "categoria", meta, ERAGDocumentType.Memory, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Search_NullProjects_DefaultsToEmptyAndMapsResults()
  {
    var service = Substitute.For<IRagRetriever>();
    KnowledgeSearchRequest? captured = null;
    service.SearchAsync(Arg.Do<KnowledgeSearchRequest>(r => captured = r), Arg.Any<CancellationToken>())
      .Returns(new List<KnowledgeSearchResult>
      {
        new("texto", 0.75, "src", EKnowledgeLane.Semantic, 0.8, 0.6,
            new List<string> { "hr" }, new List<string> { "core" }, true,
            new Dictionary<string, string> { ["a"] = "b" })
      });
    var handler = new SearchDocumentsQueryHandler(service);
    var query = new SearchDocumentsQuery(
      "q", TopK: 3, DocumentType: ERAGDocumentType.Memory,
      Projects: null, ModuleScope: "core", UserIdOrEmail: "u@x");

    var res = await handler.Handle(query, CancellationToken.None);

    var dto = Assert.Single(res);
    Assert.Equal("texto", dto.Content);
    Assert.Equal(0.75, dto.Score);
    Assert.Equal("src", dto.Source);
    Assert.Equal("Semantic", dto.Lane);
    Assert.Equal(0.8, dto.Confidence);
    Assert.Equal(0.6, dto.Freshness);
    Assert.Equal(new List<string> { "hr" }, dto.ProjectScope);
    Assert.Equal(new List<string> { "core" }, dto.ModuleScope);
    Assert.True(dto.HumanApproved);
    // Projects null vira lista vazia no request de busca; demais campos repassados.
    Assert.NotNull(captured);
    Assert.Empty(captured!.Projects);
    Assert.Equal(3, captured.TopK);
    Assert.Equal(ERAGDocumentType.Memory, captured.DocumentType);
    Assert.Equal("core", captured.ModuleScope);
    Assert.Equal("u@x", captured.UserIdOrEmail);
  }

  [Fact]
  public async Task Search_WithProjects_PassesThemThrough()
  {
    var service = Substitute.For<IRagRetriever>();
    KnowledgeSearchRequest? captured = null;
    service.SearchAsync(Arg.Do<KnowledgeSearchRequest>(r => captured = r), Arg.Any<CancellationToken>())
      .Returns(new List<KnowledgeSearchResult>());
    var handler = new SearchDocumentsQueryHandler(service);

    var res = await handler.Handle(
      new SearchDocumentsQuery("q", Projects: new List<string> { "p1", "p2" }), CancellationToken.None);

    Assert.Empty(res);
    Assert.Equal(2, captured!.Projects.Count);
  }
}
