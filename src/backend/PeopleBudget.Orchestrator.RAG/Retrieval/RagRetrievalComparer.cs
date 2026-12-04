using System.Diagnostics;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

/// <summary>
/// Comparativo Vetorial x BM25 do "Pergunte para IA" sobre <c>rag_documents</c>.
///
/// <para>Usa os mesmos indices do <see cref="MongoVectorSearch"/> (<c>vector_index</c> e
/// <c>search_index</c>) e o mesmo filtro de escopo (<c>metadata.projectScope</c>), mas sem a
/// cascata hibrido -&gt; BM25 -&gt; regex: cada lado roda isolado, em paralelo, e o que
/// falhar aparece como falha. O ponto critico e o lado vetorial sem vetor: o
/// <see cref="HybridSearchExecutor"/> trata vetor vazio como "rode o BM25", entao o
/// comparador nem chama o executor nesse caso e devolve <c>indisponivel</c>.</para>
/// </summary>
public class RagRetrievalComparer : IRagRetrievalComparer
{
  internal const string MethodVector = "vector";
  internal const string MethodBm25 = "bm25";
  internal const string StatusOk = "ok";
  internal const string StatusEmpty = "sem-resultado";
  internal const string StatusUnavailable = "indisponivel";

  internal const string ReasonNoEmbeddingKey =
    "Sem chave de embedding (OpenAI) no projeto: sem o vetor da pergunta a busca vetorial nao roda.";
  internal const string ReasonEmbeddingFailed =
    "Falha ao gerar o embedding da pergunta; a busca vetorial nao rodou.";
  internal const string ReasonCorpusWithoutVectors =
    "Acervo sem vetor: nenhum documento do escopo tem embedding gravado.";
  internal const string ReasonVectorEmpty = "A busca vetorial nao encontrou trechos para a pergunta.";
  internal const string ReasonBm25Empty = "O BM25 nao encontrou trechos com os termos da pergunta.";

  private const int SnippetLength = 320;

  private readonly IMongoCollection<RAGDocument> _collection;
  private readonly IRagEmbeddingGenerator _embedding;
  private readonly IRagProjectScopeResolver _scopeResolver;
  private readonly ILogger<RagRetrievalComparer> _logger;

  public RagRetrievalComparer(
    IMongoDatabase database,
    IRagEmbeddingGenerator embedding,
    IRagProjectScopeResolver scopeResolver,
    ILogger<RagRetrievalComparer> logger)
  {
    _collection = database.GetCollection<RAGDocument>("rag_documents");
    _embedding = embedding;
    _scopeResolver = scopeResolver;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<RetrievalComparisonResult> CompareAsync(
    string question,
    IReadOnlyCollection<string>? projects,
    int topK,
    CancellationToken ct = default)
  {
    var scope = await _scopeResolver.ResolveAsync(projects, ct);
    var filter = MongoVectorSearch.BuildProjectScopeFilter(scope.AllProjects ? null : scope.Slugs);
    var k = Math.Clamp(topK, 1, 20);

    var vectorTask = RunVectorAsync(question, filter, k, ct);
    var bm25Task = RunBm25Async(question, filter, k, ct);
    await Task.WhenAll(vectorTask, bm25Task);

    var vector = await vectorTask;
    var bm25 = await bm25Task;

    return new RetrievalComparisonResult(
      vector,
      bm25,
      RetrievalComparisonMetrics.Compute(
        vector.Hits.Select(h => h.Source).ToList(),
        bm25.Hits.Select(h => h.Source).ToList()));
  }

  /// <summary>
  /// Lado vetorial: gera o embedding e roda so o <c>$vectorSearch</c>. Sem vetor, ou com
  /// zero resultado num acervo que nao tem vetor, volta <c>indisponivel</c> com o motivo.
  /// </summary>
  private async Task<RetrievalSideResult> RunVectorAsync(
    string question, BsonDocument? filter, int topK, CancellationToken ct)
  {
    var watch = Stopwatch.StartNew();

    float[] vector;
    try
    {
      vector = await _embedding.GenerateEmbeddingAsync(question, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Comparativo: falha ao gerar o embedding da pergunta.");
      return Side(MethodVector, StatusUnavailable, ReasonEmbeddingFailed, watch, []);
    }

    if (vector.Length == 0)
      return Side(MethodVector, StatusUnavailable, ReasonNoEmbeddingKey, watch, []);

    var documents = await SearchAsync(BuildRequest(question, vector, filter, topK, vectorOnly: true), ct);
    if (documents.Count > 0)
      return Side(MethodVector, StatusOk, null, watch, documents);

    var hasVectors = await HasVectorizedDocumentsAsync(filter, ct);
    return hasVectors
      ? Side(MethodVector, StatusEmpty, ReasonVectorEmpty, watch, [])
      : Side(MethodVector, StatusUnavailable, ReasonCorpusWithoutVectors, watch, []);
  }

  /// <summary>Lado BM25: vetor vazio, que o executor traduz em <c>$search</c> puro.</summary>
  private async Task<RetrievalSideResult> RunBm25Async(
    string question, BsonDocument? filter, int topK, CancellationToken ct)
  {
    var watch = Stopwatch.StartNew();
    var documents = await SearchAsync(BuildRequest(question, [], filter, topK, vectorOnly: false), ct);
    return documents.Count > 0
      ? Side(MethodBm25, StatusOk, null, watch, documents)
      : Side(MethodBm25, StatusEmpty, ReasonBm25Empty, watch, []);
  }

  /// <summary>Executa a busca no Atlas. Ponto de extensao dos testes, que nao tem cluster Atlas.</summary>
  /// <param name="request">Requisicao montada para um dos lados.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Documentos devolvidos, com <c>score</c>.</returns>
  protected virtual Task<IReadOnlyList<BsonDocument>> SearchAsync(
    HybridSearchExecutor.HybridSearchRequest request, CancellationToken ct)
    => HybridSearchExecutor.ExecuteAsync(_collection, request, _logger, ct);

  /// <summary>
  /// Diz se ha ao menos um documento vetorizado no escopo. So roda quando o vetorial voltou
  /// vazio, para separar "acervo sem vetor" de "nada parecido com a pergunta"; o
  /// <c>limit 1</c> encerra no primeiro documento que casar.
  /// </summary>
  /// <param name="scopeFilter">Filtro de escopo do projeto.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Verdadeiro quando existe documento com embedding.</returns>
  protected virtual async Task<bool> HasVectorizedDocumentsAsync(BsonDocument? scopeFilter, CancellationToken ct)
  {
    try
    {
      var query = new BsonDocument("embedding.0", new BsonDocument("$exists", true));
      if (scopeFilter is not null)
        query.AddRange(scopeFilter);
      var raw = _collection.Database.GetCollection<BsonDocument>(_collection.CollectionNamespace.CollectionName);
      return await raw.Find(query).Project(new BsonDocument("_id", 1)).Limit(1).AnyAsync(ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Comparativo: nao foi possivel conferir se o acervo tem vetor.");
      return true;
    }
  }

  private static HybridSearchExecutor.HybridSearchRequest BuildRequest(
    string question, float[] vector, BsonDocument? filter, int topK, bool vectorOnly)
    => new(
      VectorIndexName: "vector_index",
      SearchIndexName: "search_index",
      EmbeddingPath: "embedding",
      Query: question,
      QueryVector: vector,
      LexicalFieldPaths: new[] { "content" },
      VectorFilter: filter?.DeepClone().AsBsonDocument,
      TopK: topK,
      VectorWeight: vectorOnly ? 1 : 0,
      LexicalWeight: vectorOnly ? 0 : 1,
      VectorOnly: vectorOnly,
      Lane: vectorOnly ? "compare-vector" : "compare-bm25");

  private static RetrievalSideResult Side(
    string method, string status, string? reason, Stopwatch watch, IReadOnlyList<BsonDocument> documents)
    => new(method, status, reason, (int)watch.ElapsedMilliseconds, documents.Select(d => ToHit(d, method)).ToList());

  private static KeywordKnowledgeHit ToHit(BsonDocument document, string method)
  {
    var source = document.GetValue("source", string.Empty).ToString() ?? string.Empty;
    return new KeywordKnowledgeHit(
      Title: DeriveTitle(document, source),
      Source: string.IsNullOrWhiteSpace(source) ? "(sem fonte)" : source,
      Snippet: Truncate(document.GetValue("content", string.Empty).ToString() ?? string.Empty),
      Lane: method,
      Score: Math.Round(document.GetValue("score", 0.0).ToDouble(), 4));
  }

  private static string DeriveTitle(BsonDocument document, string source)
  {
    if (document.TryGetValue("metadata", out var metadata) && metadata.IsBsonDocument
        && metadata.AsBsonDocument.TryGetValue("title", out var title) && title.IsString
        && !string.IsNullOrWhiteSpace(title.AsString))
      return title.AsString;

    if (string.IsNullOrWhiteSpace(source)) return "(sem titulo)";
    var normalized = source.Replace('\\', '/').TrimEnd('/');
    var slash = normalized.LastIndexOf('/');
    return slash >= 0 && slash < normalized.Length - 1 ? normalized[(slash + 1)..] : normalized;
  }

  private static string Truncate(string content)
  {
    var flat = content.Replace("\r", " ").Replace("\n", " ").Trim();
    return flat.Length <= SnippetLength ? flat : flat[..SnippetLength] + "…";
  }
}
