using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

public class RagRetriever : IRagRetriever
{
  private readonly IRagVectorSearch _ragService;
  private readonly IMongoCollection<ExecutionMemoryDocument> _executionMemories;
  private readonly IRagEmbeddingGenerator _embeddingService;
  private readonly IRagQueryClassifier _classifier;
  private readonly IRagReranker _reranker;
  private readonly RagRankingSettings _rankingSettings;
  private readonly IHostEnvironment _environment;
  private readonly ILogger<RagRetriever> _logger;
  private readonly IRagProjectScopeResolver? _scopeResolver;

  public RagRetriever(
    IRagVectorSearch ragService,
    IMongoDatabase database,
    IRagEmbeddingGenerator embeddingService,
    IRagQueryClassifier classifier,
    IRagReranker reranker,
    IOptions<RagMemorySettings> settings,
    IOptions<RagRankingSettings> rankingSettings,
    IHostEnvironment environment,
    ILogger<RagRetriever> logger,
    IRagProjectScopeResolver? scopeResolver = null)
  {
    _ragService = ragService;
    _executionMemories = database.GetCollection<ExecutionMemoryDocument>("rag_execution_memories");
    _embeddingService = embeddingService;
    _classifier = classifier;
    _reranker = reranker;
    _rankingSettings = rankingSettings.Value;
    _environment = environment;
    _logger = logger;
    _scopeResolver = scopeResolver;
  }

  public async Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(
    KnowledgeSearchRequest request,
    CancellationToken ct = default)
  {
    if (_scopeResolver is not null)
    {
      var scope = await _scopeResolver.ResolveAsync(request.Projects, ct);
      request = request with { Projects = scope.Slugs };
    }
    var topK = Math.Max(1, request.TopK);
    var poolSize = ResolveCandidatePoolSize(topK);
    var poolRequest = poolSize > topK ? request with { TopK = poolSize } : request;

    var strategy = await _classifier.ClassifyAsync(request.Query, request.UserIdOrEmail, ct);
    var queryVector = await SafeGenerateEmbeddingAsync(request.Query, ct);

    var results = new List<KnowledgeSearchResult>();

    if (request.DocumentType is null or ERAGDocumentType.Documentation)
      results.AddRange(await SearchDocumentsAsync(poolRequest, ct));

    if (request.DocumentType is null or ERAGDocumentType.Memory)
      results.AddRange(await SearchMemoryAsync(poolRequest, queryVector, ct));

    var pool = results
      .Select(result => result with { Score = BoostByStrategy(result, strategy) * AuthorityMultiplier(result) * CategoryBoost(result) })
      .OrderByDescending(result => result.Score)
      .ThenByDescending(result => result.Confidence)
      .Take(poolSize)
      .ToList();

    if (poolSize <= topK)
      return pool;

    return await _reranker.RerankAsync(request.Query, pool, topK, request.UserIdOrEmail, ct);
  }

  /// <summary>
  /// Applies the configurable category boost (KnowledgeRanking:CategoryBoosts) on the
  /// merged score. Runs after the strategy boost, so the humanApproved bonus applied by
  /// <see cref="BoostByStrategy"/> is preserved. Results without a category use 1.0.
  /// </summary>
  /// <param name="result">The merged search result.</param>
  /// <returns>The multiplier for the result category.</returns>
  private double CategoryBoost(KnowledgeSearchResult result)
  {
    if (result.Metadata is not null &&
        result.Metadata.TryGetValue("category", out var category) &&
        !string.IsNullOrWhiteSpace(category) &&
        _rankingSettings.CategoryBoosts.TryGetValue(category, out var boost))
      return boost;

    return 1.0;
  }

  private static double AuthorityMultiplier(KnowledgeSearchResult result)
  {
    var source = (result.Source ?? string.Empty).Replace('\\', '/').ToLowerInvariant();

    if (source.Contains("/cypress/") || source.Contains("/e2e/") ||
        source.Contains(".cy.") || source.Contains(".spec.") || source.Contains(".test.") ||
        source.Contains("/tests/") || source.Contains("/__tests__/"))
      return 0.5;

    if (result.Metadata is not null &&
        result.Metadata.TryGetValue("tier", out var tierStr) &&
        int.TryParse(tierStr, out var tier))
      return tier switch
      {
        1 => 1.15,
        3 => 0.9,
        _ => 1.0
      };

    return 1.0;
  }

  private async Task<IReadOnlyList<KnowledgeSearchResult>> SearchDocumentsAsync(
    KnowledgeSearchRequest request,
    CancellationToken ct)
  {
    var docs = await _ragService.SearchAsync(
      request.Query,
      ERAGDocumentType.Documentation,
      request.TopK,
      ct,
      request.UserIdOrEmail,
      request.Projects);

    return docs.Select(doc => new KnowledgeSearchResult(
      doc.Content,
      doc.Score,
      doc.Source,
      EKnowledgeLane.ProjectKnowledge,
      Confidence: doc.Metadata is not null && doc.Metadata.TryGetValue("confidence", out var value)
        && double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var confidence)
          ? Math.Clamp(confidence, 0, 1) : Math.Clamp(doc.Score, 0, 1),
      Freshness: 1,
      ProjectScope: request.Projects.ToList(),
      ModuleScope: request.ModuleScope is null ? new List<string>() : new List<string> { request.ModuleScope },
      HumanApproved: false,
      Metadata: doc.Metadata)).ToList();
  }

  private async Task<IReadOnlyList<KnowledgeSearchResult>> SearchMemoryAsync(
    KnowledgeSearchRequest request,
    float[] queryVector,
    CancellationToken ct)
    => await SearchReusableAsync(
        _executionMemories,
        request,
        queryVector,
        EKnowledgeLane.Episodic,
        new[] { "content", "title", "activity" },
        ct);

  private async Task<IReadOnlyList<KnowledgeSearchResult>> SearchReusableAsync<TDocument>(
    IMongoCollection<TDocument> collection,
    KnowledgeSearchRequest request,
    float[] queryVector,
    EKnowledgeLane lane,
    IReadOnlyList<string> lexicalPaths,
    CancellationToken ct)
    where TDocument : KnowledgeMemoryDocumentBase
  {
    var filter = new BsonDocument();
    if (request.Projects.Count > 0)
      filter["projectScope"] = new BsonDocument(
        "$in",
        new BsonArray(request.Projects.Select(p => (BsonValue)p.ToLowerInvariant())));

    var hybridRequest = new HybridSearchExecutor.HybridSearchRequest(
      VectorIndexName: "vector_index",
      SearchIndexName: "search_index",
      EmbeddingPath: "embedding",
      Query: request.Query,
      QueryVector: queryVector,
      LexicalFieldPaths: lexicalPaths,
      VectorFilter: filter.ElementCount > 0 ? filter : null,
      TopK: request.TopK,
      VectorWeight: 0.7,
      LexicalWeight: 0.3,
      VectorOnly: true,
      Lane: lane.ToString());

    var documents = (await HybridSearchExecutor.ExecuteAsync(collection, hybridRequest, _logger, ct))
      .Where(doc => !doc.GetValue("discarded", false).ToBoolean())
      .ToList();

    if (documents.Count == 0)
      return await SearchReusableRegexFallbackAsync(collection, request, lane, ct);

    var collectionName = ResolveMemoryCollectionName(lane);

    return documents.Select(doc => new KnowledgeSearchResult(
      doc.GetValue("content", "").AsString,
      doc.GetValue("score", 0.0).ToDouble(),
      doc.GetValue("title", "").AsString,
      lane,
      doc.GetValue("confidence", 0.0).ToDouble(),
      CalculateFreshness(BsonValueToDate(doc.GetValue("freshUntil", BsonNull.Value))),
      ToStringList(doc.GetValue("projectScope", new BsonArray())),
      ToStringList(doc.GetValue("moduleScope", new BsonArray())),
      doc.GetValue("humanApproved", false).ToBoolean(),
      WithDiagnostics(BsonMetadataToDictionary(doc), collectionName, "atlas-hybrid"))).ToList();
  }

  private async Task<IReadOnlyList<KnowledgeSearchResult>> SearchReusableRegexFallbackAsync<TDocument>(
    IMongoCollection<TDocument> collection,
    KnowledgeSearchRequest request,
    EKnowledgeLane lane,
    CancellationToken ct)
    where TDocument : KnowledgeMemoryDocumentBase
  {
    var filter = Builders<TDocument>.Filter.And(
      Builders<TDocument>.Filter.Regex(
        x => x.Content,
        new BsonRegularExpression(EscapeRegex(request.Query), "i")),
      Builders<TDocument>.Filter.Ne(x => x.Discarded, true));
    if (request.Projects.Count > 0)
      filter &= Builders<TDocument>.Filter.AnyIn(x => x.ProjectScope, request.Projects);

    var documents = await collection
      .Find(filter)
      .Limit(Math.Max(1, request.TopK))
      .ToListAsync(ct);

    LogRegexFallback(
      lane,
      request.TopK,
      documents.Count,
      documents.Count == 0 ? 0 : documents.Max(doc => ScoreText(request.Query, doc.Content)));

    return documents.Select(doc => new KnowledgeSearchResult(
      doc.Content,
      ScoreText(request.Query, doc.Content),
      doc.Title,
      lane,
      doc.Confidence,
      CalculateFreshness(doc.FreshUntil),
      doc.ProjectScope,
      doc.ModuleScope,
      doc.HumanApproved,
      WithDiagnostics(doc.Metadata, ResolveMemoryCollectionName(lane), "mongo-regex"))).ToList();
  }

  /// <summary>
  /// Telemetria por consulta que cai no fallback por <c>$regex</c> — substring, sem ranking,
  /// sem stemming, sem stopwords. E degradacao em QUALQUER ambiente.
  ///
  /// <para>O aviso era rebaixado a Information em Development (RIC-227). Como o operador
  /// trabalha justamente em Development, o alarme ficava calado no unico lugar onde alguem
  /// leria: a busca vinha caindo no regex ha semanas sem ninguem perceber. O ambiente entra
  /// na mensagem em vez de decidir se ela aparece.</para>
  /// </summary>
  /// <param name="lane">Knowledge lane that fell back to regex.</param>
  /// <param name="topK">Requested TopK.</param>
  /// <param name="returned">Number of results returned.</param>
  /// <param name="maxScore">Maximum lexical score among the results.</param>
  private void LogRegexFallback(EKnowledgeLane lane, int topK, int returned, double maxScore)
    => _logger.LogWarning(
      "Knowledge search DEGRADED to regexFallback. Environment={Environment} Lane={Lane} TopK={TopK} Returned={Returned} MaxScore={MaxScore:0.000}. Check embeddings/API key/Atlas indexes (rag-audit).",
      _environment.EnvironmentName,
      lane,
      topK,
      returned,
      maxScore);

  private async Task<float[]> SafeGenerateEmbeddingAsync(string query, CancellationToken ct)
  {
    try
    {
      return await _embeddingService.GenerateEmbeddingAsync(query, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Failed to generate query embedding. Hybrid search will fall back to regex.");
      return Array.Empty<float>();
    }
  }

  /// <summary>
  /// How many candidates to retrieve before the rerank narrows them down.
  ///
  /// <para>The rerank can only promote what retrieval brought in: asking for exactly TopK and
  /// then reordering it changes the order of an already-cut list, which is not the point. The
  /// pool is therefore wider than TopK, and falls back to TopK when the rerank is off.</para>
  /// </summary>
  /// <param name="topK">Number of results the caller asked for.</param>
  /// <returns>Pool size to retrieve.</returns>
  private int ResolveCandidatePoolSize(int topK)
    => _rankingSettings.RerankEnabled
      ? Math.Max(topK, _rankingSettings.RerankCandidatePool)
      : topK;

  private static double BoostByStrategy(KnowledgeSearchResult result, ERetrievalStrategy strategy)
    => strategy switch
    {
      ERetrievalStrategy.Exact => result.Score,
      ERetrievalStrategy.Semantic => result.Score * (result.Confidence <= 0 ? 1 : result.Confidence),
      ERetrievalStrategy.Hybrid => result.Score + (result.HumanApproved ? 0.1 : 0),
      _ => result.Score
    };

  private static double ScoreText(string query, string content)
  {
    var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (terms.Length == 0)
      return 0;

    var matches = terms.Count(term => content.Contains(term, StringComparison.OrdinalIgnoreCase));
    return (double)matches / terms.Length;
  }

  private static double CalculateFreshness(DateTime freshUntil)
    => freshUntil >= DateTime.UtcNow ? 1 : 0.5;

  private static string EscapeRegex(string value)
    => System.Text.RegularExpressions.Regex.Escape(value);

  private static Dictionary<string, string> WithDiagnostics(
    Dictionary<string, string>? metadata,
    string collection,
    string searchType,
    params (string Key, string Value)[] values)
  {
    var enriched = metadata is null
      ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
      : new Dictionary<string, string>(metadata, StringComparer.OrdinalIgnoreCase);

    enriched["collection"] = collection;
    enriched["searchType"] = searchType;

    foreach (var (key, value) in values)
      enriched[key] = value;

    return enriched;
  }

  private static string ResolveMemoryCollectionName(EKnowledgeLane lane)
    => lane switch
    {
      EKnowledgeLane.Episodic => "rag_execution_memories",
      _ => "knowledge"
    };

  private static List<string> ToStringList(BsonValue value)
  {
    if (value is BsonArray array)
      return array.Where(v => v.IsString).Select(v => v.AsString).ToList();

    return new List<string>();
  }

  private static DateTime BsonValueToDate(BsonValue value)
    => value switch
    {
      BsonDateTime dt => dt.ToUniversalTime(),
      _ => DateTime.MinValue
    };

  private static Dictionary<string, string>? BsonMetadataToDictionary(BsonDocument doc)
  {
    if (!doc.Contains("metadata") || !doc["metadata"].IsBsonDocument)
      return null;

    return doc["metadata"].AsBsonDocument.Elements
      .ToDictionary(e => e.Name, e => e.Value.ToString() ?? string.Empty);
  }
}
