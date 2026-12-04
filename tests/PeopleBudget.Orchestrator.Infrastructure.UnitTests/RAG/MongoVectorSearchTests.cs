using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// MongoVectorSearch orquestra embedding + Atlas hybrid search + fallback filesystem.
// Sem chave OpenAI o embedding volta vazio, o HybridSearchExecutor curto-circuita
// (sem tocar o cluster) e a busca devolve lista vazia — esse e o caminho unit.
// IndexAsync/DeleteAsync sao cobertos com a colecao Mongo mockada (persistencia
// real e integracao, fora do escopo).
public class MongoRAGServiceTests
{
  private readonly IMongoDatabase _database = Substitute.For<IMongoDatabase>();
  private readonly IMongoCollection<RAGDocument> _collection = Substitute.For<IMongoCollection<RAGDocument>>();
  private readonly IRagEmbeddingGenerator _embedding = Substitute.For<IRagEmbeddingGenerator>();
  private readonly ILogger<MongoVectorSearch> _logger = Substitute.For<ILogger<MongoVectorSearch>>();
  private readonly IRagQueryLogger _queryLogger = Substitute.For<IRagQueryLogger>();

  private MongoVectorSearch NewService()
  {
    _database.GetCollection<RAGDocument>("rag_documents", Arg.Any<MongoCollectionSettings>()).Returns(_collection);
    // Embedding vazio -> hybrid search curto-circuita, sem rede.
    _embedding.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(Array.Empty<float>());

    var fsConfig = Substitute.For<IConfiguration>();
    fsConfig["RAG:BasePath"].Returns((string?)null);
    var fileSystem = new FileSystemSearchService(
      Substitute.For<IMongoDatabase>(), fsConfig, Substitute.For<ILogger<FileSystemSearchService>>());

    return new MongoVectorSearch(_database, _embedding, fileSystem, _logger, _queryLogger);
  }

  [Fact]
  public async Task SearchAsync_DefaultOverload_WhenEmbeddingEmpty_ReturnsEmpty()
  {
    var results = await NewService().SearchAsync("consulta");

    Assert.Empty(results);
  }

  [Theory]
  [InlineData(ERAGDocumentType.Documentation)]
  [InlineData(null)]
  public async Task SearchAsync_WithDocumentTypeFilter_ReturnsEmptyOnEmptyEmbedding(ERAGDocumentType? documentType)
  {
    // Exercita BuildDocumentTypeFilter com valor e com null.
    var results = await NewService().SearchAsync("consulta", documentType);

    Assert.Empty(results);
  }

  [Fact]
  public async Task IndexAsync_PersistsDocumentAndReturnsId()
  {
    _collection.InsertOneAsync(Arg.Any<RAGDocument>(), Arg.Any<InsertOneOptions?>(), Arg.Any<CancellationToken>())
      .Returns(Task.CompletedTask);
    var service = NewService();

    var id = await service.IndexAsync("conteudo", "fonte.md", "categoria");

    Assert.NotEqual(Guid.Empty, id);
    await _collection.Received(1).InsertOneAsync(
      Arg.Is<RAGDocument>(d =>
        d.Content == "conteudo" &&
        d.Source == "fonte.md" &&
        d.Category == "categoria" &&
        d.Metadata != null),
      Arg.Any<InsertOneOptions?>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task IndexAsync_WithMetadata_KeepsProvidedMetadata()
  {
    _collection.InsertOneAsync(Arg.Any<RAGDocument>(), Arg.Any<InsertOneOptions?>(), Arg.Any<CancellationToken>())
      .Returns(Task.CompletedTask);
    var metadata = new Dictionary<string, string> { ["k"] = "v" };

    await NewService().IndexAsync("c", "s", "cat", metadata);

    await _collection.Received(1).InsertOneAsync(
      Arg.Is<RAGDocument>(d => d.Metadata.ContainsKey("k") && d.Metadata["k"] == "v"),
      Arg.Any<InsertOneOptions?>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DeleteAsync_DelegatesToCollection()
  {
    _collection.DeleteOneAsync(Arg.Any<FilterDefinition<RAGDocument>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<DeleteResult>(new DeleteResult.Acknowledged(1)));
    var id = Guid.NewGuid();

    await NewService().DeleteAsync(id);

    await _collection.Received(1).DeleteOneAsync(Arg.Any<FilterDefinition<RAGDocument>>(), Arg.Any<CancellationToken>());
  }
}
