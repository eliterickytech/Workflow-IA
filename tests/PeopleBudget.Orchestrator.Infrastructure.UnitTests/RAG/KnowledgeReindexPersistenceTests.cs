using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.RAG.Configuration;
using PeopleBudget.Orchestrator.RAG.Indexing;
using PeopleBudget.Orchestrator.RAG.Persistence;
using PeopleBudget.Orchestrator.RAG.Retrieval;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

[Collection("mongo")]
public sealed class KnowledgeReindexPersistenceTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("knowledge_reindex_" + Guid.NewGuid().ToString("N"));
  private readonly string _root = Path.Combine(Path.GetTempPath(), "knowledge_reindex_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task FullIndexRemovesMissingFileReferencesAndPreservesOtherIndexers()
  {
    var (indexer, _, path) = await Setup();
    await File.WriteAllTextAsync(path, "# Regra\n\nDocumento completo valido para a verificacao de remocao de referencias obsoletas.");
    await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());
    var documents = _database.GetCollection<RAGDocument>("rag_documents");
    var uploaded = new RAGDocument { Id = Guid.NewGuid(), Content = "Documento enviado", Source = "upload.md", Category = "upload", Metadata = new() { ["indexer"] = "upload" } };
    await documents.InsertOneAsync(uploaded);
    File.Delete(path);
    var result = await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());
    Assert.Equal(1, result.RemovedChunks);
    Assert.Equal(uploaded.Id, (await documents.Find(_ => true).SingleAsync()).Id);
  }

  [Fact]
  public async Task KnowledgeMigrationsRegisterSourcesIdempotentlyAndEnableRetrievalWithoutChangingWorkflowSteps()
  {
    var workflows = _database.GetCollection<MongoDB.Bson.BsonDocument>("workflows");
    var steps = new MongoDB.Bson.BsonArray { new MongoDB.Bson.BsonDocument("agentName", "Backend") };
    await workflows.InsertOneAsync(new MongoDB.Bson.BsonDocument { { "_id", "wf" }, { "useRAG", false }, { "steps", steps } });
    var context = new Migrations.Core.MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    for (var i = 0; i < 2; i++)
    {
      await new Migrations.Scripts.M058_KnowledgeDocumentSources().UpAsync(context);
      await new Migrations.Scripts.M059_ActivityKnowledgeRequired().UpAsync(context);
    }
    Assert.Equal(2, await _database.GetCollection<MongoDB.Bson.BsonDocument>("rag_folder_sources").CountDocumentsAsync(_ => true));
    var saved = await workflows.Find(_ => true).SingleAsync();
    Assert.True(saved["useRAG"].AsBoolean);
    Assert.Equal(steps, saved["steps"]);
  }

  [Fact]
  public async Task ReindexKeepsLongDocumentTailAndProjectScopeThenSkipsAnUnchangedFile()
  {
    var (indexer, embeddings, path) = await Setup();
    var body = "# Documento\n\n" + string.Concat(Enumerable.Repeat("## Secao\n\nConteudo completo da regra de negocio com detalhes e comportamento esperado.\n\n", 500))
      + "## Encerramento\n\nMARCADOR_FINAL_EXCLUSIVO comprova a indexacao do documento depois dos primeiros vinte e quatro mil caracteres.";
    await File.WriteAllTextAsync(path, body);
    var result = await indexer.IndexAsync(new DocumentKnowledgeIndexRequest(ForceFullReindex: true));
    Assert.Equal(1, result.FilesIndexed);
    Assert.Empty(result.Warnings);
    var chunks = await _database.GetCollection<RAGDocument>("rag_documents").Find(_ => true).ToListAsync();
    Assert.Contains(chunks, c => c.Content.Contains("MARCADOR_FINAL_EXCLUSIVO"));
    Assert.All(chunks, c => Assert.Equal("hr-peoplebudget", c.Metadata["projectScope"]));
    Assert.All(chunks, c => Assert.Equal(chunks.Count.ToString(), c.Metadata["chunkCount"]));
    embeddings.ClearReceivedCalls();
    var unchanged = await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());
    Assert.Equal(0, unchanged.FilesIndexed);
    await embeddings.DidNotReceive().GenerateEmbeddingsAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
    await _database.GetCollection<RAGDocument>("rag_documents").DeleteOneAsync(c => c.Id == chunks[0].Id);
    var repaired = await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());
    Assert.Equal(1, repaired.FilesIndexed);
    Assert.Equal(chunks.Count, await _database.GetCollection<RAGDocument>("rag_documents").CountDocumentsAsync(_ => true));
  }

  [Fact]
  public async Task FailedEmbeddingLeavesPreviousDocumentSearchableAndIncompleteChunksAreNotAcceptedAsCurrent()
  {
    var (indexer, embeddings, path) = await Setup();
    await File.WriteAllTextAsync(path, "# Regra\n\nVersao original completa da documentacao com evidencia preservada para consulta.");
    await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());
    var collection = _database.GetCollection<RAGDocument>("rag_documents");
    var original = await collection.Find(_ => true).SingleAsync();
    await File.WriteAllTextAsync(path, "# Regra\n\nNova versao da documentacao com alteracoes e falha durante a geracao dos embeddings.");
    embeddings.GenerateEmbeddingsAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException<IReadOnlyList<float[]>>(new InvalidOperationException("Embedding indisponivel")));
    await Assert.ThrowsAsync<InvalidOperationException>(() => indexer.IndexAsync(new DocumentKnowledgeIndexRequest()));
    var preserved = await collection.Find(_ => true).SingleAsync();
    Assert.Equal(original.Id, preserved.Id);
    Assert.Equal(original.Content, preserved.Content);
  }

  [Theory]
  [InlineData("sharing")]
  [InlineData("owner")]
  [InlineData("category")]
  public async Task UnchangedContent_ReindexesWhenSourceOwnershipSharingOrCategoryChanges(string change)
  {
    var (indexer, _, path) = await Setup();
    var sources = _database.GetCollection<RAGFolderSource>("rag_folder_sources");
    var source = await sources.Find(_ => true).SingleAsync();
    source.ProjectSlug = "hr-peoplebudget";
    source.IsShared = change == "sharing";
    await sources.ReplaceOneAsync(s => s.Id == source.Id, source);
    await File.WriteAllTextAsync(path, "# Regra\n\nConteudo mantido enquanto a fonte muda de escopo, compartilhamento ou categoria.");
    await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());

    source.IsShared = false;
    if (change == "owner")
    {
      var other = Domain.Aggregates.Project.Project.Create("Outro", "other-project", "d", Guid.NewGuid());
      await _database.GetCollection<Domain.Aggregates.Project.Project>("projects").InsertOneAsync(other);
      source.ProjectSlug = other.Slug;
    }
    if (change == "category") source.Category = "updated-category";
    await sources.ReplaceOneAsync(s => s.Id == source.Id, source);

    var updated = await indexer.IndexAsync(new DocumentKnowledgeIndexRequest());
    Assert.Equal(1, updated.FilesIndexed);
    var chunks = await _database.GetCollection<RAGDocument>("rag_documents").Find(_ => true).ToListAsync();
    var expectedOwner = await _database.GetCollection<Domain.Aggregates.Project.Project>("projects")
      .Find(p => p.Slug == source.ProjectSlug).SingleAsync();
    Assert.NotEmpty(chunks);
    Assert.All(chunks, chunk =>
    {
      Assert.Equal("false", chunk.Metadata["shared"]);
      Assert.Equal(source.ProjectSlug, chunk.Metadata["projectScope"]);
      Assert.Equal(expectedOwner.Id.Value.ToString(), chunk.Metadata["projectId"]);
      Assert.Equal(source.Category, chunk.Category);
    });
    Assert.Equal(0, (await indexer.IndexAsync(new DocumentKnowledgeIndexRequest())).FilesIndexed);
  }

  private async Task<(FolderDocumentIndexer, IRagEmbeddingGenerator, string)> Setup()
  {
    var project = Domain.Aggregates.Project.Project.Create("PeopleBudget", "hr-peoplebudget", "d", Guid.NewGuid());
    await _database.GetCollection<Domain.Aggregates.Project.Project>("projects").InsertOneAsync(project);
    var sourcePath = Path.Combine(_root, "data", "hr-peoplebudget", "out", "TEST-1");
    Directory.CreateDirectory(sourcePath);
    await _database.GetCollection<RAGFolderSource>("rag_folder_sources").InsertOneAsync(new RAGFolderSource
    {
      Id = Guid.NewGuid(), Path = "data/hr-peoplebudget/out", Category = "activity-outputs", Recursive = true, Extensions = [".md"]
    });
    var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["RAG:BasePath"] = _root }).Build();
    var embeddings = Substitute.For<IRagEmbeddingGenerator>();
    embeddings.ExpectedDimensions.Returns(1024);
    embeddings.GenerateEmbeddingsAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
      .Returns(call => (IReadOnlyList<float[]>)Enumerable.Range(0, call.ArgAt<IReadOnlyList<string>>(0).Count).Select(_ => new float[1024]).ToList());
    var writer = new MongoVectorSearch(_database, embeddings,
      new FileSystemSearchService(_database, config, NullLogger<FileSystemSearchService>.Instance),
      NullLogger<MongoVectorSearch>.Instance, Substitute.For<IRagQueryLogger>());
    return (new FolderDocumentIndexer(_database, writer, Options.Create(new RagChunkingSettings()), config,
      NullLogger<FolderDocumentIndexer>.Instance), embeddings, Path.Combine(sourcePath, "tecnico.md"));
  }

  public void Dispose()
  {
    _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
    if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
  }
}
