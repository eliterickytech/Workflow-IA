using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.RAG.Diagnostics;
using PeopleBudget.Orchestrator.RAG.Jobs;
using PeopleBudget.Orchestrator.RAG.Retrieval;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

[Collection("mongo")]
public class ProjectKnowledgeIsolationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _db = fixture.Database.Client.GetDatabase("knowledge_scope_" + Guid.NewGuid().ToString("N"));
  private readonly Guid _first = Guid.NewGuid();
  private readonly Guid _second = Guid.NewGuid();

  private Task Seed()
    => _db.GetCollection<BsonDocument>("rag_documents").InsertManyAsync(new[]
    {
      Doc("first.md", _first.ToString(), false), Doc("second.md", _second.ToString(), false),
      Doc("shared.md", "", true), Doc("legacy.md", "", false)
    });

  private static BsonDocument Doc(string source, string project, bool shared)
    => new() { { "source", source }, { "content", "cancelamento lote contabil" }, { "category", "business_rules" },
      { "createdAt", DateTime.UtcNow }, { "metadata", new BsonDocument { { "projectId", project }, { "shared", shared ? "true" : "false" } } } };

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task TextSearchFiltersBothRegexAndMongoTextBranches(bool textIndex)
  {
    await Seed();
    if (textIndex)
      await _db.GetCollection<BsonDocument>("rag_documents").Indexes.CreateOneAsync(
        new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Text("content")));
    var resolver = Substitute.For<IRagProjectScopeResolver>();
    resolver.ResolveAsync(Arg.Any<IReadOnlyCollection<string>?>(), Arg.Any<CancellationToken>())
      .Returns(new RagProjectScope(false, [_first], ["primeiro"]));
    var search = new MongoTextSearch(_db, Substitute.For<IRagQueryLogger>(), resolver);
    var hits = await search.SearchAsync("cancelamento", Domain.Enums.ERAGDocumentType.Documentation, 20);
    Assert.Equal(new[] { "first.md", "shared.md" }, hits.Select(h => h.Source).OrderBy(s => s));
  }

  [Fact]
  public async Task UploadedDocumentGetsItsValidatedOwnerAndCannotDeclareItselfShared()
  {
    var resolver = Substitute.For<IRagProjectScopeResolver>();
    resolver.ResolveAsync(Arg.Any<IReadOnlyCollection<string>?>(), Arg.Any<CancellationToken>())
      .Returns(new RagProjectScope(false, [_first], ["primeiro"]));
    var embeddings = Substitute.For<IRagEmbeddingGenerator>();
    embeddings.GenerateEmbeddingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new float[1024]);
    var filesystem = new FileSystemSearchService(_db, new ConfigurationBuilder().Build(), NullLogger<FileSystemSearchService>.Instance);
    var writer = new MongoVectorSearch(_db, embeddings, filesystem, NullLogger<MongoVectorSearch>.Instance, Substitute.For<IRagQueryLogger>(), resolver);
    await writer.IndexAsync("Conteudo", "upload.md", "documentacao", new() { ["shared"] = "true", ["projectScope"] = "outro" });
    var document = await _db.GetCollection<BsonDocument>("rag_documents").Find(_ => true).SingleAsync();
    Assert.Equal(_first.ToString(), document["metadata"]["projectId"].AsString);
    Assert.Equal("primeiro", document["metadata"]["projectScope"].AsString);
    Assert.Equal("false", document["metadata"]["shared"].AsString);
  }

  [Fact]
  public async Task DocumentDetailCannotBypassTheProjectFilterByKnowingThePath()
  {
    await Seed();
    var user = Substitute.For<ICurrentUserService>();
    user.ActiveProjectId.Returns(_first);
    user.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.Of([_first]));
    var reader = new MongoIndexReader(_db, new ConfigurationBuilder().Build(), user);
    Assert.NotNull(await reader.GetDocumentAsync("first.md"));
    Assert.NotNull(await reader.GetDocumentAsync("shared.md"));
    Assert.Null(await reader.GetDocumentAsync("second.md"));
    Assert.Null(await reader.GetDocumentAsync("legacy.md"));
  }

  [Fact]
  public async Task MigrationClassifiesLegacyDocumentsWithoutMakingUnknownOwnersShared()
  {
    var projects = _db.GetCollection<BsonDocument>("projects");
    await projects.InsertManyAsync(new[]
    {
      new BsonDocument { { "_id", _first.ToString() }, { "slug", "hr-peoplebudget" } },
      new BsonDocument { { "_id", _second.ToString() }, { "slug", "workflowai" } }
    });
    await _db.GetCollection<BsonDocument>("rag_documents").InsertManyAsync(new[]
    {
      Doc("docs/peoplebudget/database/README.md", "", false),
      Doc("docs/manual/manual-do-usuario.md", "", false),
      Doc(".ai/_shared/instructions/review.md", "", false), Doc("unknown.md", "", false)
    });
    var migration = new Migrations.Scripts.M060_ProjectScopedKnowledge();
    var context = new Migrations.Core.MongoMigrationContext(_db, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var docs = await _db.GetCollection<BsonDocument>("rag_documents").Find(_ => true).ToListAsync();
    Assert.Equal(_first.ToString(), docs.Single(d => d["source"].AsString.StartsWith("docs/peoplebudget"))["metadata"]["projectId"]);
    Assert.Equal(_second.ToString(), docs.Single(d => d["source"].AsString.StartsWith("docs/manual"))["metadata"]["projectId"]);
    Assert.Equal("true", docs.Single(d => d["source"].AsString.StartsWith(".ai/_shared"))["metadata"]["shared"]);
    Assert.Equal("_unassigned", docs.Single(d => d["source"] == "unknown.md")["metadata"]["projectScope"]);
    Assert.All(docs, d => Assert.Equal("cancelamento lote contabil", d["content"].AsString));
  }

  [Fact]
  public void JobsFromDifferentProjectsOrUsersAreNeverDeduplicatedTogether()
  {
    var queue = new RagJobQueue();
    var first = queue.Enqueue(new RagJob { Kind = ERagJobKind.Reindex, Id = Guid.NewGuid(), ProjectId = _first, UserIdOrEmail = "one" });
    var second = queue.Enqueue(new RagJob { Kind = ERagJobKind.Reindex, Id = Guid.NewGuid(), ProjectId = _second, UserIdOrEmail = "one" });
    var otherUser = queue.Enqueue(new RagJob { Kind = ERagJobKind.Reindex, Id = Guid.NewGuid(), ProjectId = _first, UserIdOrEmail = "two" });
    Assert.NotEqual(first.Id, second.Id);
    Assert.NotEqual(first.Id, otherUser.Id);
    Assert.Equal(first.Id, queue.Enqueue(new RagJob { Kind = ERagJobKind.Reindex, Id = Guid.NewGuid(), ProjectId = _first, UserIdOrEmail = "one" }).Id);
  }

  [Fact]
  public async Task ChangingActiveProjectChangesTheCacheKeyBeforeAnyCacheHit()
  {
    var resolver = Substitute.For<IRagProjectScopeResolver>();
    resolver.ResolveAsync(Arg.Any<IReadOnlyCollection<string>?>(), Arg.Any<CancellationToken>())
      .Returns(new RagProjectScope(false, [_first], ["primeiro"]), new RagProjectScope(false, [_second], ["segundo"]));
    var inner = Substitute.For<IRagRetriever>();
    inner.SearchAsync(Arg.Any<KnowledgeSearchRequest>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<KnowledgeSearchResult>());
    using var memory = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10 });
    var cached = new CachedRagRetriever(inner, memory, NullLogger<CachedRagRetriever>.Instance, resolver);
    var query = new KnowledgeSearchRequest("cancelamento", [], UserIdOrEmail: "one");
    await cached.SearchAsync(query);
    await cached.SearchAsync(query);
    await inner.Received(1).SearchAsync(Arg.Is<KnowledgeSearchRequest>(r => r.Projects.Single() == "primeiro"), Arg.Any<CancellationToken>());
    await inner.Received(1).SearchAsync(Arg.Is<KnowledgeSearchRequest>(r => r.Projects.Single() == "segundo"), Arg.Any<CancellationToken>());
  }

  public void Dispose() => _db.Client.DropDatabase(_db.DatabaseNamespace.DatabaseName);
}
