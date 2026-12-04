using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Diagnostics;

public class RagDiagnostics : IRagDiagnostics
{
  private const string VectorIndexName = "vector_index";
  private const string SearchIndexName = "search_index";

  private static readonly string[] EmbeddingCollections =
  {
    "rag_documents",
    "rag_execution_memories"
  };

  private readonly IMongoDatabase _database;
  private readonly IMongoCollection<RAGDocument> _ragDocuments;
  private readonly IRagRetriever _retrievalService;
  private readonly IOpenAIConnectionResolver _connectionResolver;
  private readonly IRagEmbeddingGenerator _embeddingService;
  private readonly ILogger<RagDiagnostics> _logger;
  private readonly IRagProjectScopeResolver? _scopeResolver;

  public RagDiagnostics(
    IMongoDatabase database,
    IRagRetriever retrievalService,
    IOpenAIConnectionResolver connectionResolver,
    IRagEmbeddingGenerator embeddingService,
    ILogger<RagDiagnostics> logger,
    IRagProjectScopeResolver? scopeResolver = null)
  {
    _database = database;
    _ragDocuments = database.GetCollection<RAGDocument>("rag_documents");
    _retrievalService = retrievalService;
    _connectionResolver = connectionResolver;
    _embeddingService = embeddingService;
    _logger = logger;
    _scopeResolver = scopeResolver;
  }

  public async Task<KnowledgeEmbeddingsAuditResult> AuditEmbeddingsAsync(CancellationToken ct = default)
  {
    var scope = _scopeResolver is null ? null : await _scopeResolver.ResolveAsync(null, ct);
    var documentFilter = new BsonDocumentFilterDefinition<RAGDocument>(ScopeFilter(scope, "rag_documents"));
    var connection = await _connectionResolver.ResolveAsync(ct);
    var documentCount = (int)await _ragDocuments.CountDocumentsAsync(documentFilter, cancellationToken: ct);
    var documentEmbeddingCount = (int)await _ragDocuments.CountDocumentsAsync(
      documentFilter & Builders<RAGDocument>.Filter.Size(document => document.Embedding, EmbeddingDimensions.Default),
      cancellationToken: ct);

    var categories = await BuildCoverageAsync(_ragDocuments, "category", ScopeFilter(scope, "rag_documents"), ct);

    var searchIndexes = await AuditSearchIndexesAsync(ct);
    var environment = await AuditEnvironmentAsync(connection is not null, scope, ct);

    return new KnowledgeEmbeddingsAuditResult(
      connection is not null,
      connection?.Source,
      documentCount,
      documentEmbeddingCount,
      categories,
      searchIndexes,
      environment);
  }

  /// <summary>
  /// Builds the environment snapshot for the audit: MongoDB server version, live probes
  /// of $rankFusion and $vectorSearch, embedding statistics per rag_* collection and the
  /// effective search path verdict.
  /// </summary>
  /// <param name="embeddingsAvailable">Whether an embedding connection could be resolved.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The environment audit.</returns>
  private async Task<KnowledgeSearchEnvironmentAudit> AuditEnvironmentAsync(
    bool embeddingsAvailable,
    RagProjectScope? scope,
    CancellationToken ct)
  {
    var serverVersion = await GetServerVersionAsync(ct);
    var (rankFusionAvailable, rankFusionError) = await ProbeRankFusionAsync(ct);
    var (vectorAvailable, vectorError) = await ProbeVectorSearchAsync(ct);

    var stats = new List<KnowledgeCollectionEmbeddingStats>();
    foreach (var collectionName in EmbeddingCollections)
      stats.Add(await BuildCollectionStatsAsync(collectionName, ScopeFilter(scope, collectionName), ct));

    var effectivePath = ResolveEffectiveSearchPath(embeddingsAvailable, vectorAvailable, rankFusionAvailable);

    return new KnowledgeSearchEnvironmentAudit(
      serverVersion,
      rankFusionAvailable,
      rankFusionError,
      vectorAvailable,
      vectorError,
      effectivePath,
      stats);
  }

  /// <summary>
  /// Resolves the effective retrieval path verdict: regexFallback when embeddings or
  /// $vectorSearch are unavailable; otherwise rankFusion when the stage is supported,
  /// or vectorOnly.
  /// </summary>
  /// <param name="embeddingsAvailable">Embedding connection resolved.</param>
  /// <param name="vectorSearchAvailable">$vectorSearch stage usable.</param>
  /// <param name="rankFusionAvailable">$rankFusion stage usable.</param>
  /// <returns>"rankFusion", "vectorOnly" or "regexFallback".</returns>
  private static string ResolveEffectiveSearchPath(
    bool embeddingsAvailable,
    bool vectorSearchAvailable,
    bool rankFusionAvailable)
  {
    if (!embeddingsAvailable || !vectorSearchAvailable)
      return "regexFallback";

    return rankFusionAvailable ? "rankFusion" : "vectorOnly";
  }

  /// <summary>
  /// Reads the MongoDB server version through the buildInfo command.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The version string, or null when the command fails.</returns>
  private async Task<string?> GetServerVersionAsync(CancellationToken ct)
  {
    try
    {
      var buildInfo = await _database.RunCommandAsync<BsonDocument>(
        new BsonDocument("buildInfo", 1),
        cancellationToken: ct);
      return buildInfo.GetValue("version", BsonNull.Value).IsBsonNull
        ? null
        : buildInfo["version"].AsString;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogDebug(ex, "Failed to read MongoDB buildInfo.");
      return null;
    }
  }

  /// <summary>
  /// Probes $rankFusion support by running a minimal aggregate against rag_documents.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>Availability flag plus the captured error, when any.</returns>
  private async Task<(bool Available, string? Error)> ProbeRankFusionAsync(CancellationToken ct)
  {
    try
    {
      var pipeline = new[]
      {
        new BsonDocument("$rankFusion", new BsonDocument(
          "input",
          new BsonDocument(
            "pipelines",
            new BsonDocument(
              "probe",
              new BsonArray
              {
                new BsonDocument("$sort", new BsonDocument("_id", 1)),
                new BsonDocument("$limit", 1)
              })))),
        new BsonDocument("$limit", 1)
      };

      await _database.GetCollection<BsonDocument>("rag_documents")
        .Aggregate<BsonDocument>(pipeline, cancellationToken: ct)
        .ToListAsync(ct);

      return (true, null);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return (false, ex.Message);
    }
  }

  /// <summary>
  /// Probes $vectorSearch support (and the vector_index) by running a minimal aggregate
  /// with a zero vector against rag_documents.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>Availability flag plus the captured error, when any.</returns>
  private async Task<(bool Available, string? Error)> ProbeVectorSearchAsync(CancellationToken ct)
  {
    try
    {
      var zeroVector = new BsonArray(Enumerable.Repeat((BsonValue)0.0, EmbeddingDimensions.Default));
      var pipeline = new[]
      {
        new BsonDocument("$vectorSearch", new BsonDocument
        {
          { "index", VectorIndexName },
          { "path", "embedding" },
          { "queryVector", zeroVector },
          { "numCandidates", 1 },
          { "limit", 1 }
        })
      };

      await _database.GetCollection<BsonDocument>("rag_documents")
        .Aggregate<BsonDocument>(pipeline, cancellationToken: ct)
        .ToListAsync(ct);

      return (true, null);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return (false, ex.Message);
    }
  }

  /// <summary>
  /// Lists the Atlas Search indexes (vector_index and search_index) of every rag_*
  /// collection that carries embeddings via $listSearchIndexes.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>One audit item per expected index.</returns>
  private async Task<IReadOnlyList<KnowledgeSearchIndexAuditItem>> AuditSearchIndexesAsync(CancellationToken ct)
  {
    var items = new List<KnowledgeSearchIndexAuditItem>();

    foreach (var collectionName in EmbeddingCollections)
    {
      List<BsonDocument> indexes;
      try
      {
        indexes = await _database.GetCollection<BsonDocument>(collectionName)
          .Aggregate<BsonDocument>(
            new[] { new BsonDocument("$listSearchIndexes", new BsonDocument()) },
            cancellationToken: ct)
          .ToListAsync(ct);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        foreach (var indexName in new[] { VectorIndexName, SearchIndexName })
          items.Add(new KnowledgeSearchIndexAuditItem(
            collectionName, indexName, "unknown", Exists: false, Status: null, Queryable: false, Error: ex.Message));
        continue;
      }

      foreach (var indexName in new[] { VectorIndexName, SearchIndexName })
      {
        var index = indexes.FirstOrDefault(i => i.GetValue("name", "").AsString == indexName);
        if (index is null)
        {
          items.Add(new KnowledgeSearchIndexAuditItem(
            collectionName, indexName, "unknown", Exists: false, Status: null, Queryable: false));
          continue;
        }

        items.Add(new KnowledgeSearchIndexAuditItem(
          collectionName,
          indexName,
          index.GetValue("type", "unknown").AsString,
          Exists: true,
          Status: index.TryGetValue("status", out var status) ? status.ToString() : null,
          Queryable: index.TryGetValue("queryable", out var queryable) && queryable.ToBoolean()));
      }
    }

    return items;
  }

  /// <summary>
  /// Computes the embedding statistics of one collection: totals, documents with the
  /// expected dimension, empty/missing embeddings, unexpected dimensions and documents
  /// flagged with needsEmbedding.
  /// </summary>
  /// <param name="collectionName">Collection to inspect.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The statistics item (zeroed when the aggregation fails).</returns>
  private async Task<KnowledgeCollectionEmbeddingStats> BuildCollectionStatsAsync(
    string collectionName,
    BsonDocument projectFilter,
    CancellationToken ct)
  {
    var embeddingSize = new BsonDocument(
      "$size",
      new BsonDocument("$ifNull", new BsonArray { "$embedding", new BsonArray() }));

    var pipeline = new[]
    {
      new BsonDocument("$match", projectFilter),
      new BsonDocument("$group", new BsonDocument
      {
        { "_id", BsonNull.Value },
        { "total", new BsonDocument("$sum", 1) },
        {
          "embedded",
          SumWhen(new BsonDocument("$eq", new BsonArray { embeddingSize, EmbeddingDimensions.Default }))
        },
        {
          "empty",
          SumWhen(new BsonDocument("$eq", new BsonArray { embeddingSize, 0 }))
        },
        {
          "wrongDimension",
          SumWhen(new BsonDocument("$and", new BsonArray
          {
            new BsonDocument("$gt", new BsonArray { embeddingSize, 0 }),
            new BsonDocument("$ne", new BsonArray { embeddingSize, EmbeddingDimensions.Default })
          }))
        },
        {
          "needsEmbedding",
          SumWhen(new BsonDocument("$eq", new BsonArray
          {
            new BsonDocument("$ifNull", new BsonArray { "$needsEmbedding", false }),
            true
          }))
        }
      })
    };

    try
    {
      var result = await _database.GetCollection<BsonDocument>(collectionName)
        .Aggregate<BsonDocument>(pipeline, cancellationToken: ct)
        .FirstOrDefaultAsync(ct);

      if (result is null)
        return new KnowledgeCollectionEmbeddingStats(collectionName, 0, 0, 0, 0, 0);

      return new KnowledgeCollectionEmbeddingStats(
        collectionName,
        result["total"].ToInt64(),
        result["embedded"].ToInt64(),
        result["empty"].ToInt64(),
        result["wrongDimension"].ToInt64(),
        result["needsEmbedding"].ToInt64());
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Failed to compute embedding stats for {Collection}.", collectionName);
      return new KnowledgeCollectionEmbeddingStats(collectionName, 0, 0, 0, 0, 0);
    }
  }

  /// <summary>Documentos por pagina do reparo. 200 mantem o cursor aberto por poucos
  /// milissegundos e ainda evita ida ao banco a cada documento.</summary>
  private const int RepairBatchSize = 200;

  /// <summary>Lotes seguidos sem reparar nada antes de desistir da colecao. Protege contra
  /// laco infinito quando todo documento restante falha de forma estavel — sem isso, o filtro
  /// devolveria a mesma pagina para sempre.</summary>
  private const int MaxStalledBatches = 3;

  private static BsonDocument SumWhen(BsonDocument condition)
    => new("$sum", new BsonDocument("$cond", new BsonArray { condition, 1, 0 }));

  /// <summary>
  /// Regera os embeddings ausentes ou com dimensao errada, em LOTES.
  ///
  /// <para>Antes a varredura era um cursor unico aberto sobre todo o filtro. Cada documento faz
  /// uma chamada de rede ao provedor de embedding, entao o cursor ficava aberto por horas e o
  /// servidor o encerrava por inatividade: a execucao terminava com exit 0 tendo processado
  /// so parte dos documentos (14.037 de 25.561 na primeira corrida real), sem erro visivel.
  /// Quem rodava precisava repetir o comando ate parar de sobrar.</para>
  ///
  /// <para>O lote resolve porque cada pagina abre e fecha o proprio cursor: o tempo gasto
  /// gerando embedding acontece com o cursor ja consumido. E como o filtro casa exatamente os
  /// documentos que AINDA faltam, a proxima pagina e sempre buscada do inicio — documento
  /// reparado sai do filtro sozinho, sem precisar de offset (que deslizaria a janela e pularia
  /// registros a cada atualizacao).</para>
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Contagem por colecao de candidatos, reparados e falhos.</returns>
  public async Task<KnowledgeEmbeddingRepairResult> RepairEmbeddingsAsync(CancellationToken ct = default)
  {
    var items = new List<KnowledgeEmbeddingRepairItem>();
    var scope = _scopeResolver is null ? null : await _scopeResolver.ResolveAsync(null, ct);

    foreach (var collectionName in EmbeddingCollections)
    {
      ct.ThrowIfCancellationRequested();

      var collection = _database.GetCollection<BsonDocument>(collectionName);
      var filter = new BsonDocument("$or", new BsonArray
      {
        new BsonDocument("needsEmbedding", true),
        new BsonDocument("$expr", new BsonDocument("$ne", new BsonArray
        {
          new BsonDocument("$size", new BsonDocument("$ifNull", new BsonArray { "$embedding", new BsonArray() })),
          EmbeddingDimensions.Default
        }))
      });

      var candidates = 0;
      if (scope is { AllProjects: false })
        filter = new BsonDocument("$and", new BsonArray { filter, collectionName == "rag_documents"
          ? new BsonDocument("metadata.projectId", new BsonDocument("$in", new BsonArray(scope.ProjectIds.Select(id => id.ToString()))))
          : new BsonDocument("projectScope", new BsonDocument("$in", new BsonArray(scope.Slugs))) });
      var repaired = 0;
      var failed = 0;
      var travado = 0;

      while (true)
      {
        ct.ThrowIfCancellationRequested();

        var pagina = await collection
          .Find(filter)
          .Project(new BsonDocument { { "_id", 1 }, { "content", 1 } })
          .Limit(RepairBatchSize)
          .ToListAsync(ct);

        if (pagina.Count == 0) break;

        var reparadosNaPagina = 0;

        foreach (var document in pagina)
        {
          ct.ThrowIfCancellationRequested();
          candidates++;

          var id = document["_id"];
          var content = document.GetValue("content", "").IsString
            ? document["content"].AsString
            : string.Empty;

          if (string.IsNullOrWhiteSpace(content))
          {
            failed++;
            await FlagNeedsEmbeddingAsync(collection, id, ct);
            continue;
          }

          var embedding = await EmbeddingGenerationRetry.ExecuteAsync(
            token => _embeddingService.GenerateEmbeddingAsync(content, token),
            _logger,
            ct);

          if (embedding.Length != EmbeddingDimensions.Default)
          {
            failed++;
            await FlagNeedsEmbeddingAsync(collection, id, ct);
            continue;
          }

          await collection.UpdateOneAsync(
            new BsonDocument("_id", id),
            new BsonDocument
            {
              { "$set", new BsonDocument("embedding", new BsonArray(embedding.Select(v => (BsonValue)(double)v))) },
              { "$unset", new BsonDocument("needsEmbedding", 1) }
            },
            cancellationToken: ct);

          repaired++;
          reparadosNaPagina++;
        }

        _logger.LogInformation(
          "Reparo de embeddings em {Collection}: {Repaired} reparados, {Failed} sem conteudo utilizavel.",
          collectionName, repaired, failed);

        if (reparadosNaPagina == 0)
        {
          travado++;

          if (travado >= MaxStalledBatches)
          {
            _logger.LogWarning(
              "Reparo de {Collection} interrompido: {Batches} lotes seguidos sem reparar nada. "
              + "Os documentos restantes ficaram marcados com needsEmbedding e continuam no filtro, "
              + "entao seguem visiveis para a proxima tentativa.",
              collectionName, travado);
            break;
          }
        }
        else
        {
          travado = 0;
        }
      }

      items.Add(new KnowledgeEmbeddingRepairItem(collectionName, candidates, repaired, failed));
    }

    return new KnowledgeEmbeddingRepairResult(items);
  }

  private static Task FlagNeedsEmbeddingAsync(
    IMongoCollection<BsonDocument> collection,
    BsonValue id,
    CancellationToken ct)
    => collection.UpdateOneAsync(
        new BsonDocument("_id", id),
        new BsonDocument("$set", new BsonDocument("needsEmbedding", true)),
        cancellationToken: ct);

  private static async Task<IReadOnlyList<KnowledgeEmbeddingCoverageItem>> BuildCoverageAsync<T>(
    IMongoCollection<T> collection,
    string scopeField,
    BsonDocument projectFilter,
    CancellationToken ct)
  {
    var embeddingSize = new BsonDocument(
      "$size",
      new BsonDocument("$ifNull", new BsonArray { "$embedding", new BsonArray() }));
    var hasExpectedEmbedding = new BsonDocument(
      "$eq",
      new BsonArray { embeddingSize, EmbeddingDimensions.Default });

    var pipeline = new[]
    {
      new BsonDocument("$match", projectFilter),
      new BsonDocument("$group", new BsonDocument
      {
        { "_id", $"${scopeField}" },
        { "total", new BsonDocument("$sum", 1) },
        { "embedded", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { hasExpectedEmbedding, 1, 0 })) }
      }),
      new BsonDocument("$sort", new BsonDocument("total", -1))
    };

    var documents = await collection
      .Aggregate<BsonDocument>(pipeline)
      .ToListAsync(ct);

    return documents
      .Select(document => new KnowledgeEmbeddingCoverageItem(
        document["_id"].IsBsonNull ? "(null)" : document["_id"].AsString,
        document["total"].ToInt32(),
        document["embedded"].ToInt32()))
      .ToList();
  }

  private static BsonDocument ScopeFilter(RagProjectScope? scope, string collection)
    => scope is null || scope.AllProjects ? new BsonDocument()
      : collection == "rag_documents"
        ? new BsonDocument("$or", new BsonArray
        {
          new BsonDocument("metadata.projectId", new BsonDocument("$in", new BsonArray(scope.ProjectIds.Select(id => id.ToString())))),
          new BsonDocument("metadata.shared", "true")
        })
        : new BsonDocument("projectScope", new BsonDocument("$in", new BsonArray(scope.Slugs)));

  public async Task<KnowledgeRetrievalProbeResult> ProbeRetrievalAsync(
    string query,
    IReadOnlyCollection<string>? projects = null,
    int topK = 5,
    CancellationToken ct = default)
  {
    var normalizedProjects = projects?
      .Where(project => !string.IsNullOrWhiteSpace(project))
      .Select(project => project.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList()
      ?? new List<string>();

    var results = await _retrievalService.SearchAsync(
      new KnowledgeSearchRequest(query, normalizedProjects, TopK: topK, DocumentType: null),
      ct);

    return new KnowledgeRetrievalProbeResult(
      query,
      normalizedProjects,
      results);
  }
}
