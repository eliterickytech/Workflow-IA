using MongoDB.Bson;
using MongoDB.Driver;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

public class MongoVectorSearch : IRagVectorSearch, IDocumentIndexer
{
  private readonly IMongoCollection<RAGDocument> _collection;
  private readonly IRagEmbeddingGenerator _embeddingService;
  private readonly FileSystemSearchService _fileSystemSearch;
  private readonly ILogger<MongoVectorSearch> _logger;
  private readonly IRagQueryLogger _queryLogger;
  private readonly IRagProjectScopeResolver? _scopeResolver;

  public MongoVectorSearch(
    IMongoDatabase database,
    IRagEmbeddingGenerator embeddingService,
    FileSystemSearchService fileSystemSearch,
    ILogger<MongoVectorSearch> logger,
    IRagQueryLogger queryLogger,
    IRagProjectScopeResolver? scopeResolver = null)
  {
    _collection = database.GetCollection<RAGDocument>("rag_documents");
    _embeddingService = embeddingService;
    _fileSystemSearch = fileSystemSearch;
    _logger = logger;
    _queryLogger = queryLogger;
    _scopeResolver = scopeResolver;
  }

  public Task<IReadOnlyList<RAGSearchResult>> SearchAsync(
    string query,
    int topK = 5,
    CancellationToken ct = default,
    string? userIdOrEmail = null)
    => SearchAsync(query, ERAGDocumentType.Documentation, topK, ct, userIdOrEmail);

  public async Task<IReadOnlyList<RAGSearchResult>> SearchAsync(
    string query,
    ERAGDocumentType? documentType,
    int topK = 5,
    CancellationToken ct = default,
    string? userIdOrEmail = null,
    IReadOnlyCollection<string>? projects = null)
  {
    if (_scopeResolver is not null)
    {
      var scope = await _scopeResolver.ResolveAsync(projects, ct);
      projects = scope.AllProjects ? null : scope.Slugs;
    }
    var semantic = await TryAsync(
      () => VectorSearchAsync(query, documentType, topK, projects, ct),
      "busca semantica",
      ct);

    if (semantic.Count > 0)
    {
      _queryLogger.Log("rag-search", query, semantic.Select(r => (r.Source, r.Score)).ToList());
      return semantic;
    }

    var lexical = await TryAsync(
      () => LexicalSearchAsync(query, topK, projects, ct),
      "busca lexica (BM25)",
      ct);

    if (lexical.Count > 0)
    {
      _queryLogger.Log("rag-search", query, lexical.Select(r => (r.Source, r.Score)).ToList());
      return lexical;
    }

    _logger.LogWarning(
      "Semantica e BM25 nao retornaram nada para \"{Query}\"; caindo na varredura por regex.",
      query);

    return await _fileSystemSearch.SearchAsync(query, topK, ct, projects);
  }

  /// <summary>
  /// Roda uma etapa da cascata e devolve lista vazia quando ela falha, para a proxima assumir.
  ///
  /// <para>Cancelamento NAO e engolido: interromper a operacao e intencao de quem chamou, nao
  /// falha de uma etapa.</para>
  /// </summary>
  /// <param name="step">A etapa a executar.</param>
  /// <param name="name">Nome da etapa, para o log dizer qual caiu.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>O resultado da etapa, ou lista vazia se ela falhar.</returns>
  private async Task<IReadOnlyList<RAGSearchResult>> TryAsync(
    Func<Task<IReadOnlyList<RAGSearchResult>>> step,
    string name,
    CancellationToken ct)
  {
    ct.ThrowIfCancellationRequested();

    try
    {
      return await step();
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "{Step} falhou; tentando a proxima etapa da cascata.", name);
      return [];
    }
  }

  /// <summary>
  /// Etapa 2 da cascata: BM25 do Atlas, sem vetor.
  ///
  /// <para>Existia so como degradacao implicita — o <see cref="HybridSearchExecutor"/> cai no
  /// caminho lexico quando o vetor chega vazio, ou seja, quando NAO ha chave de embedding. Com
  /// chave e acervo ainda sem vetorizar, a semantica devolvia zero resultado e o codigo pulava
  /// direto para a varredura por regex, que e a pior das tres.</para>
  ///
  /// <para>Medido em 10/09/2026 com 9.144 chunks sem vetor: BM25 dava MRR 0,552 e o regex dava
  /// 0,000. Pular a etapa do meio custava a busca inteira.</para>
  /// </summary>
  /// <param name="query">Texto da pergunta.</param>
  /// <param name="topK">Quantos trechos devolver.</param>
  /// <param name="projects">Escopo de projeto, quando informado.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Os trechos encontrados por BM25.</returns>
  private async Task<IReadOnlyList<RAGSearchResult>> LexicalSearchAsync(
    string query, int topK, IReadOnlyCollection<string>? projects, CancellationToken ct)
  {
    var request = new HybridSearchExecutor.HybridSearchRequest(
      VectorIndexName: "vector_index",
      SearchIndexName: "search_index",
      EmbeddingPath: "embedding",
      Query: query,
      QueryVector: [],
      LexicalFieldPaths: new[] { "content" },
      VectorFilter: BuildProjectScopeFilter(projects),
      TopK: topK,
      VectorWeight: 0,
      LexicalWeight: 1,
      VectorOnly: false,
      Lane: "documents");

    var documents = await HybridSearchExecutor.ExecuteAsync(_collection, request, _logger, ct);

    return Project(documents, "lexical-bm25");
  }

  private async Task<IReadOnlyList<RAGSearchResult>> VectorSearchAsync(
    string query, ERAGDocumentType? documentType, int topK, IReadOnlyCollection<string>? projects, CancellationToken ct)
  {
    var queryVector = await _embeddingService.GenerateEmbeddingAsync(query, ct);

    var hybridRequest = new HybridSearchExecutor.HybridSearchRequest(
      VectorIndexName: "vector_index",
      SearchIndexName: "search_index",
      EmbeddingPath: "embedding",
      Query: query,
      QueryVector: queryVector,
      LexicalFieldPaths: new[] { "content" },
      VectorFilter: BuildProjectScopeFilter(projects),
      TopK: topK,
      VectorWeight: 0.6,
      LexicalWeight: 0.4,
      VectorOnly: false,
      Lane: "documents");

    var results = await HybridSearchExecutor.ExecuteAsync(_collection, hybridRequest, _logger, ct);

    return Project(results, "atlas-hybrid");
  }

  /// <summary>
  /// Converte os documentos do Mongo em resultados de busca, marcando por QUAL etapa da cascata
  /// vieram.
  ///
  /// <para>O rotulo importa no diagnostico: ver <c>lexical-bm25</c> onde se esperava
  /// <c>atlas-hybrid</c> avisa que o acervo nao esta vetorizado, sem precisar consultar o banco
  /// para descobrir.</para>
  /// </summary>
  /// <param name="documents">Documentos devolvidos pelo Atlas.</param>
  /// <param name="searchType">Etapa que os produziu.</param>
  /// <returns>Os resultados prontos para o chamador.</returns>
  private static List<RAGSearchResult> Project(
    IReadOnlyList<BsonDocument> documents, string searchType)
    => documents.Select(doc =>
    {
      var metadata = doc.Contains("metadata") && doc["metadata"].IsBsonDocument
        ? doc["metadata"].AsBsonDocument.Elements
            .ToDictionary(e => e.Name, e => e.Value.ToString() ?? string.Empty)
        : new Dictionary<string, string>();

      metadata["collection"] = "rag_documents";
      metadata["searchType"] = doc.GetValue("retrievalPath", searchType).AsString;
      metadata["atlasIndex"] = "vector_index+search_index";

      if (!metadata.ContainsKey("category"))
        metadata["category"] = doc.GetValue("category", "").AsString;

      return new RAGSearchResult(
        doc.GetValue("content", "").AsString,
        doc.GetValue("score", 0.0).ToDouble(),
        doc.GetValue("source", "").AsString,
        metadata);
    }).ToList();

  /// <summary>
  /// Builds the project-scope filter for the documentation lane. Documents are stored
  /// with metadata.projectScope as a comma-joined string ("" for global documents), so
  /// the filter matches the requested project slugs OR the empty scope, keeping global
  /// documentation visible for every project (same convention applied by the other lanes).
  /// </summary>
  /// <param name="projects">Requested project slugs; null/empty disables the filter.</param>
  /// <returns>The $vectorSearch-compatible filter, or null when no projects were informed.</returns>
  internal static BsonDocument? BuildProjectScopeFilter(IReadOnlyCollection<string>? projects)
  {
    var normalized = projects?
      .Where(project => !string.IsNullOrWhiteSpace(project))
      .Select(project => project.Trim().ToLowerInvariant())
      .Distinct(StringComparer.Ordinal)
      .ToList();

    if (normalized is null || normalized.Count == 0)
      return null;

    var scopeValues = new BsonArray(normalized.Select(project => (BsonValue)project))
    {
      "_shared"
    };

    return new BsonDocument(
      "metadata.projectScope",
      new BsonDocument("$in", scopeValues));
  }

  public async Task<Guid> IndexAsync(
    string content, string source, string category,
    Dictionary<string, string>? metadata = null,
    ERAGDocumentType documentType = ERAGDocumentType.Documentation,
    CancellationToken ct = default)
  {
    if (_scopeResolver is not null)
    {
      var owner = metadata?.GetValueOrDefault("projectId");
      var scope = await _scopeResolver.ResolveAsync(string.IsNullOrWhiteSpace(owner) ? null : new[] { owner }, ct);
      if (scope.ProjectIds.Count != 1)
        throw new InvalidOperationException("Informe um unico projeto para indexar um documento.");
      metadata = metadata is null ? new() : new(metadata);
      metadata["projectId"] = scope.ProjectIds[0].ToString();
      metadata["projectScope"] = scope.Slugs[0];
      metadata["shared"] = "false";
    }
    var embedding = await EmbeddingGenerationRetry.ExecuteAsync(
      token => _embeddingService.GenerateEmbeddingAsync(content, token),
      _logger,
      ct);

    var document = new RAGDocument
    {
      Id = Guid.NewGuid(),
      Content = content,
      Source = source,
      Category = category,
      Metadata = metadata ?? new(),
      Embedding = embedding,
      NeedsEmbedding = embedding.Length == 0,
      CreatedAt = DateTime.UtcNow
    };

    await _collection.InsertOneAsync(document, cancellationToken: ct);
    return document.Id;
  }

  public async Task DeleteAsync(Guid documentId, CancellationToken ct = default)
  {
    await _collection.DeleteOneAsync(d => d.Id == documentId, ct);
  }

  public async Task<IReadOnlyList<Guid>> IndexBatchAsync(
    IReadOnlyList<(string Content, Dictionary<string, string> Metadata)> chunks,
    string source, string category, CancellationToken ct = default)
  {
    var documents = new List<RAGDocument>();
    foreach (var batch in chunks.Chunk(32))
    {
      using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
      timeout.CancelAfter(TimeSpan.FromSeconds(60));
      var vectors = await _embeddingService.GenerateEmbeddingsAsync(batch.Select(c => c.Content).ToList(), timeout.Token);
      if (vectors.Count != batch.Length || vectors.Any(v => v.Length != _embeddingService.ExpectedDimensions))
        throw new InvalidOperationException($"Embeddings incompletos para '{source}'. Versao anterior preservada.");
      for (var i = 0; i < batch.Length; i++)
        documents.Add(new RAGDocument
        {
          Id = Guid.NewGuid(), Content = batch[i].Content, Source = source, Category = category,
          Metadata = batch[i].Metadata, Embedding = vectors[i], NeedsEmbedding = false, CreatedAt = DateTime.UtcNow
        });
    }
    if (documents.Count > 0) await _collection.InsertManyAsync(documents, cancellationToken: ct);
    return documents.Select(d => d.Id).ToList();
  }
}
