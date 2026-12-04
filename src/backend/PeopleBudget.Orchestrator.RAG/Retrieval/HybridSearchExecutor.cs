using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

public static class HybridSearchExecutor
{
  private const string RankFusionScoreMeta = "score";

  private const string VectorScoreMeta = "vectorSearchScore";

  private const string LexicalScoreMeta = "searchScore";

  public sealed record HybridSearchRequest(
    string VectorIndexName,
    string SearchIndexName,
    string EmbeddingPath,
    string Query,
    float[] QueryVector,
    IReadOnlyList<string> LexicalFieldPaths,
    BsonDocument? VectorFilter,
    int TopK,
    double VectorWeight = 0.7,
    double LexicalWeight = 0.3,
    int CandidateMultiplier = 20,
    bool VectorOnly = false,
    string? Lane = null);

  public static async Task<IReadOnlyList<BsonDocument>> ExecuteAsync<TDocument>(
    IMongoCollection<TDocument> collection,
    HybridSearchRequest request,
    ILogger? logger = null,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(request.Query))
      return Array.Empty<BsonDocument>();

    if (request.QueryVector.Length == 0)
      return await ExecuteLexicalOnlyAsync(collection, request, logger, ct);

    if (request.VectorOnly)
      return await ExecuteVectorOnlyAsync(collection, request, logger, ct);

    try
    {
      var pipeline = BuildRankFusionPipeline(request);
      var bson = await collection
        .Aggregate<BsonDocument>(pipeline, cancellationToken: ct)
        .ToListAsync(ct);
      LogSearchPath(logger, request, "rankFusion", bson);
      return bson;
    }
    catch (MongoCommandException ex) when (IsRankFusionUnsupported(ex))
    {
      logger?.LogInformation(
        "$rankFusion indisponivel ({Message}). Combinando BM25 e vetores na aplicacao.",
        ex.Message);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      logger?.LogWarning(ex, "Fusao no servidor falhou. Combinando BM25 e vetores na aplicacao.");
    }

    var vectorTask = ExecuteVectorOnlyAsync(collection, request, logger, ct);
    var lexicalTask = ExecuteLexicalOnlyAsync(collection, request, logger, ct);
    await Task.WhenAll(vectorTask, lexicalTask);
    var merged = FuseRanks(await vectorTask, await lexicalTask, request);
    LogSearchPath(logger, request, "client-rank-fusion", merged);
    return merged;
  }

  internal static IReadOnlyList<BsonDocument> FuseRanks(
    IReadOnlyList<BsonDocument> vector, IReadOnlyList<BsonDocument> lexical, HybridSearchRequest request)
  {
    var merged = new Dictionary<BsonValue, (BsonDocument Document, double Score)>();
    foreach (var (documents, weight) in new[] { (vector, request.VectorWeight), (lexical, request.LexicalWeight) })
    {
      for (var index = 0; index < documents.Count; index++)
      {
        var document = documents[index];
        var id = document["_id"];
        var previous = merged.GetValueOrDefault(id);
        merged[id] = (document, previous.Score + weight / (60 + index + 1));
      }
    }
    return merged.Values.OrderByDescending(x => x.Score).Take(request.TopK).Select(x =>
    {
      var document = x.Document.DeepClone().AsBsonDocument;
      document["score"] = x.Score;
      document["retrievalPath"] = vector.Count > 0 && lexical.Count > 0 ? "client-rank-fusion"
        : vector.Count > 0 ? "vector-only-degraded" : "lexical-bm25";
      return document;
    }).ToList();
  }

  /// <summary>
  /// Busca so pelo indice invertido do Atlas, sem vetor nenhum (RIC-227).
  ///
  /// <para>E o caminho de quem nao tem chave de embedding. Antes ele nao existia: sem vetor
  /// o executor devolvia vazio e a chamada caia no fallback por <c>$regex</c> — sem ranking,
  /// sem stemming, sem stopwords. O ramo lexical do <c>$rankFusion</c> ja estava implementado
  /// e era inalcancavel, porque a guarda de entrada exigia vetor para qualquer caminho.</para>
  ///
  /// <para>Falha aqui devolve vazio de proposito: quem chama trata o vazio caindo para o
  /// regex, que nao depende de indice de busca configurado no cluster.</para>
  /// </summary>
  private static async Task<IReadOnlyList<BsonDocument>> ExecuteLexicalOnlyAsync<TDocument>(
    IMongoCollection<TDocument> collection,
    HybridSearchRequest request,
    ILogger? logger,
    CancellationToken ct)
  {
    try
    {
      var pipeline = BuildLexicalOnlyPipeline(request);
      var bson = await collection
        .Aggregate<BsonDocument>(pipeline, cancellationToken: ct)
        .ToListAsync(ct);
      LogSearchPath(logger, request, "lexicalOnly", bson);
      return bson;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      logger?.LogWarning(
        ex,
        "Lexical-only search failed (index '{SearchIndex}'). Returning empty so the caller can fall back.",
        request.SearchIndexName);
      return Array.Empty<BsonDocument>();
    }
  }

  private static async Task<IReadOnlyList<BsonDocument>> ExecuteVectorOnlyAsync<TDocument>(
    IMongoCollection<TDocument> collection,
    HybridSearchRequest request,
    ILogger? logger,
    CancellationToken ct)
  {
    try
    {
      var pipeline = BuildVectorOnlyPipeline(request);
      var bson = await collection
        .Aggregate<BsonDocument>(pipeline, cancellationToken: ct)
        .ToListAsync(ct);
      LogSearchPath(logger, request, "vectorOnly", bson);
      return bson;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      logger?.LogWarning(ex, "Vector-only search failed. Returning empty result.");
      return Array.Empty<BsonDocument>();
    }
  }

  /// <summary>
  /// Emits the per-query retrieval telemetry: effective search path, lane, number of
  /// results and maximum score (RIC-44 pipeline observability).
  /// </summary>
  private static void LogSearchPath(
    ILogger? logger,
    HybridSearchRequest request,
    string searchPath,
    IReadOnlyList<BsonDocument> documents)
  {
    foreach (var document in documents)
      if (!document.Contains("retrievalPath")) document["retrievalPath"] = searchPath;

    if (logger is null) return;

    var maxScore = documents.Count == 0
      ? 0.0
      : documents.Max(doc => doc.GetValue("score", 0.0).ToDouble());

    logger.LogInformation(
      "Knowledge search executed. Path={SearchPath} Lane={Lane} TopK={TopK} Returned={Returned} MaxScore={MaxScore:0.000}",
      searchPath,
      request.Lane ?? "unknown",
      request.TopK,
      documents.Count,
      maxScore);
  }

  private static BsonDocument[] BuildRankFusionPipeline(HybridSearchRequest request)
  {
    var perPipelineLimit = Math.Max(request.TopK, request.TopK * 2);

    var vectorStage = BuildVectorSearchStage(request, perPipelineLimit);
    var lexicalStage = BuildLexicalSearchStage(request, perPipelineLimit);

    var rankFusion = new BsonDocument
    {
      {
        "$rankFusion",
        new BsonDocument
        {
          {
            "input",
            new BsonDocument
            {
              {
                "pipelines",
                new BsonDocument
                {
                  { "vector", new BsonArray { vectorStage } },
                  { "lexical", new BsonArray(lexicalStage) }
                }
              }
            }
          },
          {
            "combination",
            new BsonDocument
            {
              {
                "weights",
                new BsonDocument
                {
                  { "vector", request.VectorWeight },
                  { "lexical", request.LexicalWeight }
                }
              }
            }
          },
          { "scoreDetails", false }
        }
      }
    };

    return new[]
    {
      rankFusion,
      new BsonDocument("$limit", request.TopK),
      new BsonDocument("$addFields", new BsonDocument
      {
        { "score", new BsonDocument("$meta", RankFusionScoreMeta) }
      })
    };
  }

  /// <summary>Mesmo estagio lexical do rankFusion, sozinho — e o <c>searchScore</c> do Atlas
  /// vira o <c>score</c> que o resto do pipeline ja sabe ler.</summary>
  private static BsonDocument[] BuildLexicalOnlyPipeline(HybridSearchRequest request)
    => BuildLexicalSearchStage(request, request.TopK)
      .Append(new BsonDocument("$addFields", new BsonDocument
      {
        { "score", new BsonDocument("$meta", LexicalScoreMeta) }
      }))
      .ToArray();

  private static BsonDocument[] BuildVectorOnlyPipeline(HybridSearchRequest request)
  {
    var vectorStage = BuildVectorSearchStage(request, request.TopK);

    return new[]
    {
      vectorStage,
      new BsonDocument("$addFields", new BsonDocument
      {
        { "score", new BsonDocument("$meta", VectorScoreMeta) }
      })
    };
  }

  private static BsonDocument BuildVectorSearchStage(HybridSearchRequest request, int limit)
  {
    var vectorSearch = new BsonDocument
    {
      { "index", request.VectorIndexName },
      { "path", request.EmbeddingPath },
      { "queryVector", new BsonArray(request.QueryVector.Select(v => (double)v)) },
      { "numCandidates", Math.Max(limit, limit * request.CandidateMultiplier) },
      { "limit", limit }
    };

    if (request.VectorFilter is not null && request.VectorFilter.ElementCount > 0)
      vectorSearch["filter"] = request.VectorFilter;

    return new BsonDocument("$vectorSearch", vectorSearch);
  }

  private static IEnumerable<BsonDocument> BuildLexicalSearchStage(HybridSearchRequest request, int limit)
  {
    var paths = request.LexicalFieldPaths.Count switch
    {
      0 => (BsonValue)"content",
      1 => request.LexicalFieldPaths[0],
      _ => new BsonArray(request.LexicalFieldPaths)
    };

    var textClause = new BsonDocument(
      "text",
      new BsonDocument
      {
        { "query", request.Query },
        { "path", paths }
      });

    var filterClauses = request.VectorFilter is not null
      ? TranslateVectorFilterToLexicalClauses(request.VectorFilter)
      : new BsonArray();

    var searchBody = new BsonDocument { { "index", request.SearchIndexName } };

    if (filterClauses.Count > 0)
      searchBody["compound"] = new BsonDocument
      {
        { "must", new BsonArray { textClause } },
        { "filter", filterClauses }
      };
    else
      searchBody["text"] = textClause["text"].AsBsonDocument;

    yield return new BsonDocument("$search", searchBody);

    yield return new BsonDocument("$limit", limit);
  }

  /// <summary>
  /// Translates the MQL-style filter used by $vectorSearch (field: { $in: [...] } /
  /// field: value / $or branches) into Atlas Search compound.filter clauses so the
  /// lexical branch applies the same project/module scopes as the vector branch.
  /// String values become exact-term text clauses (scope fields use the keyword
  /// analyzer), booleans become equals clauses; empty string values (global-scope
  /// convention) are skipped because they produce no lexical term.
  /// </summary>
  /// <param name="vectorFilter">The filter document built for the vector branch.</param>
  /// <returns>Atlas Search filter clauses; empty when nothing could be translated.</returns>
  private static BsonArray TranslateVectorFilterToLexicalClauses(BsonDocument vectorFilter)
  {
    var clauses = new BsonArray();

    foreach (var element in vectorFilter.Elements)
    {
      if (element.Name is "$or" or "$and" && element.Value is BsonArray branches)
      {
        var inner = new BsonArray();
        foreach (var branch in branches.OfType<BsonDocument>())
        foreach (var clause in TranslateVectorFilterToLexicalClauses(branch))
          inner.Add(clause);

        if (inner.Count == 0)
          continue;

        clauses.Add(element.Name == "$and"
          ? new BsonDocument("compound", new BsonDocument("filter", inner))
          : new BsonDocument("compound", new BsonDocument
          {
            { "should", inner },
            { "minimumShouldMatch", 1 }
          }));
        continue;
      }

      var clauseForField = TranslateFieldClause(element.Name, element.Value);
      if (clauseForField is not null)
        clauses.Add(clauseForField);
    }

    return clauses;
  }

  /// <summary>
  /// Translates a single field comparison ($in array, $eq or raw scalar) into an
  /// Atlas Search filter clause.
  /// </summary>
  /// <param name="path">Field path.</param>
  /// <param name="comparison">Comparison value from the vector filter.</param>
  /// <returns>The filter clause, or null when the value has no lexical translation.</returns>
  private static BsonDocument? TranslateFieldClause(string path, BsonValue comparison)
  {
    var values = comparison switch
    {
      BsonDocument doc when doc.Contains("$in") && doc["$in"] is BsonArray inValues => inValues.ToList(),
      BsonDocument doc when doc.Contains("$eq") => new List<BsonValue> { doc["$eq"] },
      BsonDocument => new List<BsonValue>(),
      _ => new List<BsonValue> { comparison }
    };

    var terms = values
      .Where(value => value.IsString && value.AsString.Length > 0)
      .Select(value => (BsonValue)value.AsString)
      .ToList();

    if (terms.Count > 0)
      return new BsonDocument("text", new BsonDocument
      {
        { "query", terms.Count == 1 ? terms[0] : new BsonArray(terms) },
        { "path", path }
      });

    var boolean = values.FirstOrDefault(value => value.IsBoolean);
    if (boolean is not null)
      return new BsonDocument("equals", new BsonDocument
      {
        { "path", path },
        { "value", boolean.AsBoolean }
      });

    return null;
  }

  private static bool IsRankFusionUnsupported(MongoCommandException ex)
    => ex.Message.Contains("$rankFusion", StringComparison.OrdinalIgnoreCase) ||
       ex.Message.Contains("Unrecognized pipeline stage", StringComparison.OrdinalIgnoreCase);
}
