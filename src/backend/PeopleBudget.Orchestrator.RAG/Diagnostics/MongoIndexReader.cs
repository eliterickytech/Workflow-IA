using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Diagnostics;

/// <summary>
/// Leitura das telas de administracao do conhecimento (RAG) direto das
/// collections rag_* via BsonDocument — read-only, sem class map (os shapes
/// sao dos indexadores, nao de aggregates DDD). Projecoes SEMPRE excluem o
/// campo `embedding` (1024 floats por doc).
///
/// Elegiveis: a pasta usa path+extensions+recursive do folder source E os mesmos
/// includePatterns/excludePatterns que o indexador aplica — contar sem os padroes
/// inflaria o denominador e a cobertura nunca fecharia em 100%.
/// Scans de disco sao cacheados por 60s (estatico) — a tela nao pode custar
/// segundos a cada refresh.
/// </summary>
public class MongoIndexReader : IRagIndexReader
{
  private readonly IMongoCollection<BsonDocument> _documents;
  private readonly IMongoCollection<BsonDocument> _folderSources;
  private readonly IMongoCollection<BsonDocument> _queryLogs;
  private readonly ICurrentUserService _currentUser;
  private readonly string _repoRoot;

  private static readonly object CacheLock = new();
  private static readonly Dictionary<string, (DateTime At, Dictionary<string, long> Counts)> EligibleCaches = new();

  public MongoIndexReader(
    IMongoDatabase database,
    IConfiguration configuration,
    ICurrentUserService currentUser)
  {
    _currentUser = currentUser;
    _documents = database.GetCollection<BsonDocument>("rag_documents");
    _folderSources = database.GetCollection<BsonDocument>("rag_folder_sources");
    _queryLogs = database.GetCollection<BsonDocument>("rag_query_logs");

    var configured = configuration["Cli:WorkingDirectory"];
    _repoRoot = !string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured)
      ? configured
      : Environment.CurrentDirectory;
  }

  public async Task<KnowledgeHealthDto> GetHealthAsync(CancellationToken ct = default)
  {
    var documentScope = await ProjectScopeFilterAsync("metadata.projectId", ct);
    var totalDocs = await _documents.CountDocumentsAsync(documentScope, cancellationToken: ct);

    var folders = await _folderSources.Find(await ProjectScopeFilterAsync("projectId", ct)).ToListAsync(ct);

    var now = DateTime.UtcNow;

    var distinctDocSources = (await _documents.DistinctAsync<string>("source",
      documentScope, cancellationToken: ct)).ToList();

    var eligible = GetEligibleCounts(folders);

    var sourceCoverage = new List<SourceCoverageDto>();
    foreach (var f in folders)
    {
      var path = (Str(f, "path") ?? string.Empty).Replace('\\', '/').TrimEnd('/');
      if (path.Length == 0) continue;

      var indexed = distinctDocSources.Count(s => SourceContainsDocument(f, s));

      var elig = eligible.GetValueOrDefault("folder:" + path);
      sourceCoverage.Add(new SourceCoverageDto(
        path, Str(f, "category"), Str(f, "description"),
        indexed, elig, Pct(indexed, elig)));
    }

    long indexedFiles = distinctDocSources.Count;
    long eligibleFiles = eligible.Values.Sum();

    var since = now.AddDays(-30);
    var logFilter = Builders<BsonDocument>.Filter.Gte("ts", since);
    var logScope = await _currentUser.GetProjectScopeAsync(_currentUser.ActiveProjectId, ct);
    if (!logScope.AllProjects)
      logFilter &= Builders<BsonDocument>.Filter.In("projectId", logScope.ProjectIds.Select(id => id.ToString()));
    var queryCount = await _queryLogs.CountDocumentsAsync(logFilter, cancellationToken: ct);

    long retrievedDistinct = 0;
    double? hitRatePct = null;
    var topDocuments = new List<TopDocumentDto>();
    if (queryCount > 0)
    {
      var distinctRetrieved = await _queryLogs.DistinctAsync<string>("sources", logFilter, cancellationToken: ct);
      retrievedDistinct = (await distinctRetrieved.ToListAsync(ct)).Count;

      var scored = await _queryLogs.CountDocumentsAsync(
        logFilter & Builders<BsonDocument>.Filter.Type("topScore", BsonType.Double), cancellationToken: ct);
      if (scored > 0)
      {
        var hits = await _queryLogs.CountDocumentsAsync(
          logFilter & Builders<BsonDocument>.Filter.Gte("topScore", 0.75), cancellationToken: ct);
        hitRatePct = Math.Round(hits * 100.0 / scored, 1);
      }

      topDocuments = (await _queryLogs.Aggregate()
        .Match(logFilter)
        .Unwind("sources")
        .Group(new BsonDocument { ["_id"] = "$sources", ["n"] = new BsonDocument("$sum", 1) })
        .Sort(new BsonDocument("n", -1))
        .Limit(5)
        .ToListAsync(ct))
        .Select(d => new TopDocumentDto(
          d["_id"].IsBsonNull ? "?" : d["_id"].AsString, d["n"].ToInt64()))
        .ToList();
    }

    var dimsDoc = await _documents
      .Find(documentScope & Builders<BsonDocument>.Filter.Exists("metadata.embeddingDims"))
      .Project(new BsonDocument("metadata.embeddingDims", 1))
      .FirstOrDefaultAsync(ct);
    var embeddingDims = dimsDoc?["metadata"]?["embeddingDims"]?.ToInt32()
      ?? EmbeddingDimensions.Default;

    var lastIndexedDoc = await _documents
      .Find(documentScope)
      .Project(new BsonDocument("createdAt", 1))
      .Sort(new BsonDocument("createdAt", -1))
      .FirstOrDefaultAsync(ct);
    var lastIndexed = lastIndexedDoc is not null && lastIndexedDoc.Contains("createdAt")
      ? lastIndexedDoc["createdAt"].ToUniversalTime()
      : (DateTime?)null;

    var totalIndexedFilesForUsage = Math.Max(1, indexedFiles);

    return new KnowledgeHealthDto(
      TotalDocuments: totalDocs,
      TotalFolderSources: folders.Count,
      LastIndexedAt: lastIndexed,
      IndexedFiles: indexedFiles,
      EligibleFiles: eligibleFiles,
      CoveragePct: Pct(indexedFiles, eligibleFiles),
      RetrievedDistinct: retrievedDistinct,
      UsagePct: Math.Round(retrievedDistinct * 100.0 / totalIndexedFilesForUsage, 1),
      HitRatePct: hitRatePct,
      QueryCount: queryCount,
      EmbeddingDims: embeddingDims,
      TotalSources: folders.Count,
      SourceCoverage: sourceCoverage,
      TopDocuments: topDocuments);
  }

  internal static bool SourceContainsDocument(BsonDocument source, string documentPath)
  {
    var path = (Str(source, "path") ?? string.Empty).Replace('\\', '/').TrimEnd('/');
    var normalized = documentPath.Replace('\\', '/');
    string relative;
    if (path == ".") relative = normalized;
    else if (normalized.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase)) relative = normalized[(path.Length + 1)..];
    else return false;
    if (!source.GetValue("recursive", true).ToBoolean() && relative.Contains('/')) return false;
    return MatchesPatterns(relative, Strings(source, "includePatterns"), Strings(source, "excludePatterns"));
  }

  private static double Pct(long indexed, long eligible)
    => eligible <= 0 ? (indexed > 0 ? 100 : 0) : Math.Round(Math.Min(100, indexed * 100.0 / eligible), 1);

  /// <summary>Conta arquivos elegiveis no disco. Cache estatico de 15min com
  /// stale-while-revalidate: com cache existente (mesmo vencido) responde na
  /// hora e renova em background — a tela nunca espera o scan.</summary>
  private Dictionary<string, long> GetEligibleCounts(List<BsonDocument> folders)
  {
    var key = _repoRoot + "|" + string.Join('|', folders.Select(f => f.ToJson()).OrderBy(s => s, StringComparer.Ordinal));
    Dictionary<string, long>? cached;
    bool fresh;
    lock (CacheLock)
    {
      var entry = EligibleCaches.GetValueOrDefault(key);
      cached = entry.Counts;
      fresh = cached is not null && (DateTime.UtcNow - entry.At).TotalMinutes < 15;
    }

    if (cached is not null)
    {
      if (!fresh)
      {
        var foldersCopy = folders.Select(f => (BsonDocument)f.DeepClone()).ToList();
        _ = Task.Run(() => ComputeAndCacheEligible(foldersCopy, key));
      }
      return cached;
    }

    return ComputeAndCacheEligible(folders, key);
  }

  private Dictionary<string, long> ComputeAndCacheEligible(List<BsonDocument> folders, string key)
  {
    var result = new Dictionary<string, long>(StringComparer.Ordinal);

    foreach (var f in folders)
    {
      var rel = (Str(f, "path") ?? string.Empty).Replace('\\', '/').TrimEnd('/');
      if (rel.Length == 0) continue;
      var abs = Path.Combine(_repoRoot, rel.Replace('/', Path.DirectorySeparatorChar));
      var recursive = f.GetValue("recursive", false).ToBoolean();
      var extensions = Strings(f, "extensions");
      var includePatterns = Strings(f, "includePatterns");
      var excludePatterns = Strings(f, "excludePatterns");
      result["folder:" + rel] =
        CountFolderFiles(abs, extensions, recursive, includePatterns, excludePatterns);
    }

    lock (CacheLock)
    {
      if (EligibleCaches.Count > 64) EligibleCaches.Clear();
      EligibleCaches[key] = (DateTime.UtcNow, result);
    }
    return result;
  }

  private static readonly HashSet<string> IgnoredDirs = new(StringComparer.OrdinalIgnoreCase)
  { ".git", "bin", "obj", "node_modules", "dist", "coverage", ".angular" };

  private static long WalkCount(string root, Func<string, bool> fileMatches, bool recursive, bool pruneIgnored)
  {
    long count = 0;
    var stack = new Stack<string>();
    stack.Push(root);
    while (stack.Count > 0)
    {
      var dir = stack.Pop();
      try
      {
        foreach (var file in Directory.EnumerateFiles(dir))
          if (fileMatches(file)) count++;

        if (!recursive) continue;
        foreach (var sub in Directory.EnumerateDirectories(dir))
        {
          if (pruneIgnored && IgnoredDirs.Contains(Path.GetFileName(sub))) continue;
          stack.Push(sub);
        }
      }
      catch (Exception) { }
    }
    return count;
  }

  /// <summary>
  /// Conta os arquivos que o indexador REALMENTE consideraria: alem da extensao, aplica os
  /// mesmos <c>includePatterns</c>/<c>excludePatterns</c> declarados na fonte.
  ///
  /// <para>Sem os padroes o denominador inflava e a cobertura nunca fechava em 100%.
  /// <c>data/hr-peoplebudget/out</c> e o caso claro: a fonte so aceita o quarteto canonico
  /// (spec/plan/tasks/progress) mais lessons-learned, refinamento, finalizacao e README —
  /// os demais .md da pasta nunca foram candidatos, mas apareciam na tela como deficit de
  /// indexacao em vez de exclusao deliberada.</para>
  /// </summary>
  /// <param name="absolutePath">Caminho absoluto da pasta-fonte.</param>
  /// <param name="extensions">Extensoes aceitas pela fonte.</param>
  /// <param name="recursive">Se a varredura desce nos subdiretorios.</param>
  /// <param name="includePatterns">Globs de inclusao; vazio aceita tudo que passou na extensao.</param>
  /// <param name="excludePatterns">Globs de exclusao, avaliados antes da inclusao.</param>
  /// <returns>Quantidade de arquivos elegiveis.</returns>
  private static long CountFolderFiles(
    string absolutePath,
    List<string> extensions,
    bool recursive,
    List<string> includePatterns,
    List<string> excludePatterns)
  {
    if (!Directory.Exists(absolutePath)) return 0;
    return WalkCount(absolutePath,
      file => (extensions.Count == 0
          || extensions.Any(e => file.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
        && MatchesPatterns(
            Path.GetRelativePath(absolutePath, file).Replace(Path.DirectorySeparatorChar, '/'),
            includePatterns, excludePatterns),
      recursive, pruneIgnored: true);
  }

  /// <summary>Mesma semantica de glob do <c>FolderDocumentIndexer</c>: padrao com
  /// barra casa contra o caminho relativo a fonte, o resto contra o nome do arquivo.</summary>
  /// <param name="relativeToSource">Caminho do arquivo relativo a raiz da fonte, com barras "/".</param>
  /// <param name="includePatterns">Globs de inclusao; vazio aceita tudo.</param>
  /// <param name="excludePatterns">Globs de exclusao, avaliados antes da inclusao.</param>
  /// <returns>True quando o arquivo sobrevive aos dois conjuntos.</returns>
  internal static bool MatchesPatterns(
    string relativeToSource, List<string> includePatterns, List<string> excludePatterns)
  {
    if (includePatterns.Count == 0 && excludePatterns.Count == 0) return true;

    var slash = relativeToSource.LastIndexOf('/');
    var fileName = slash >= 0 ? relativeToSource[(slash + 1)..] : relativeToSource;

    if (excludePatterns.Any(p => MatchesGlob(p, fileName, relativeToSource))) return false;

    return includePatterns.Count == 0
      || includePatterns.Any(p => MatchesGlob(p, fileName, relativeToSource));
  }

  /// <summary>Glob simples (<c>*</c> e <c>?</c>), sem distincao de caixa.</summary>
  /// <param name="pattern">Padrao glob.</param>
  /// <param name="fileName">Nome do arquivo.</param>
  /// <param name="relativeToSource">Caminho relativo a fonte.</param>
  /// <returns>True quando casa.</returns>
  internal static bool MatchesGlob(string pattern, string fileName, string relativeToSource)
  {
    if (string.IsNullOrWhiteSpace(pattern)) return false;
    var target = pattern.Contains('/') ? relativeToSource : fileName;
    var regex = "^" + Regex.Escape(pattern.Trim()).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
    return Regex.IsMatch(target, regex, RegexOptions.IgnoreCase);
  }

  /// <summary>Le um array de strings do documento da fonte; ausente vira lista vazia.</summary>
  /// <param name="doc">Documento da fonte.</param>
  /// <param name="field">Nome do campo.</param>
  /// <returns>Os valores string do array.</returns>
  private static List<string> Strings(BsonDocument doc, string field)
    => doc.TryGetValue(field, out var value) && value.IsBsonArray
      ? value.AsBsonArray.Where(v => v.IsString).Select(v => v.AsString).ToList()
      : [];

  /// <summary>Mesma elegibilidade do CodeKnowledgeIndexer.EnumerateEligibleFiles
  /// (ignores identicos), mas com poda de diretorios em vez de filtro por path.</summary>

  /// <summary>RIC-95: filtro de escopo por projeto sobre o campo `field` (string com o
  /// projectId). Administrador Global -> vazio (sem filtro). Demais -> itens do projeto
  /// ativo + compartilhados (campo ausente ou vazio). Legado sem o campo = compartilhado.
  /// `field` = `metadata.projectId` (documents) ou `projectId` (chunks/repos/folders).</summary>
  private async Task<FilterDefinition<BsonDocument>> ProjectScopeFilterAsync(string field, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(_currentUser.ActiveProjectId, ct);
    if (scope.AllProjects) return Builders<BsonDocument>.Filter.Empty;

    var b = Builders<BsonDocument>.Filter;
    var ids = scope.ProjectIds.Select(g => g.ToString()).ToList();
    return field == "metadata.projectId"
      ? b.Or(b.In(field, ids), b.Eq("metadata.shared", "true"))
      : b.Or(b.In(field, ids), b.Eq("isShared", true));
  }

  /// <summary>Rotulo de documento sem categoria; a tela o devolve como valor de filtro.</summary>
  internal const string NoCategory = "(sem categoria)";

  /// <summary>
  /// Filtro da listagem de documentos: escopo de projeto + categoria + busca na origem.
  ///
  /// <para><see cref="NoCategory"/> volta da tela como valor do combo; casar por igualdade
  /// nao acharia nada, entao vira "categoria ausente, nula ou vazia".</para>
  /// </summary>
  /// <param name="scope">Filtro de escopo de projeto.</param>
  /// <param name="category">Categoria escolhida; vazio nao filtra.</param>
  /// <param name="search">Trecho da origem, sem distincao de caixa; vazio nao filtra.</param>
  /// <returns>O filtro combinado.</returns>
  internal static FilterDefinition<BsonDocument> DocumentsFilter(
    FilterDefinition<BsonDocument> scope, string? category, string? search)
  {
    var b = Builders<BsonDocument>.Filter;
    var filter = scope;
    if (!string.IsNullOrWhiteSpace(category))
      filter &= category.Trim() == NoCategory
        ? b.In("category", new BsonValue[] { BsonNull.Value, string.Empty })
        : b.Eq("category", category.Trim());
    if (!string.IsNullOrWhiteSpace(search))
      filter &= b.Regex("source",
        new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(search.Trim()), "i"));
    return filter;
  }

  /// <summary>
  /// Contagem de arquivos por categoria, do maior para o menor. Nulo e vazio somam em
  /// <see cref="NoCategory"/> — senao a tela recebia dois itens com o mesmo rotulo.
  /// </summary>
  /// <param name="groups">Pares (categoria crua, arquivos) vindos da agregacao.</param>
  /// <returns>Categorias distintas com o total de arquivos.</returns>
  internal static List<CategoryCoverageDto> MergeCategories(IEnumerable<(string? Category, long Count)> groups)
    => groups
      .GroupBy(g => string.IsNullOrEmpty(g.Category) ? NoCategory : g.Category)
      .Select(g => new CategoryCoverageDto(g.Key, g.Sum(x => x.Count)))
      .OrderByDescending(c => c.Count)
      .ThenBy(c => c.Category, StringComparer.OrdinalIgnoreCase)
      .ToList();

  /// <summary>
  /// Pagina de arquivos indexados (chunks agrupados por origem), filtrada no servidor.
  ///
  /// <para>As categorias saem do MESMO escopo de projeto, sem categoria nem busca: o combo
  /// da tela so lista o que o usuario enxerga, e a soma bate com o total sem filtro.</para>
  /// </summary>
  /// <param name="category">Categoria a filtrar.</param>
  /// <param name="search">Trecho da origem.</param>
  /// <param name="page">Pagina, base 1.</param>
  /// <param name="pageSize">Itens por pagina.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Itens da pagina, total filtrado e categorias do escopo.</returns>
  public async Task<RagDocumentsPageDto> ListDocumentsAsync(
    string? category, string? search, int page, int pageSize, CancellationToken ct = default)
  {
    var scope = await ProjectScopeFilterAsync("metadata.projectId", ct);
    var filter = DocumentsFilter(scope, category, search);

    var facet = await _documents.Aggregate()
      .Match(filter)
      .Project(new BsonDocument
      {
        ["source"] = 1,
        ["category"] = 1,
        ["module"] = "$metadata.module",
        ["topic"] = "$metadata.topic",
        ["createdAt"] = 1,
        ["len"] = new BsonDocument("$strLenCP", new BsonDocument("$ifNull", new BsonArray { "$content", "" })),
      })
      .Group(new BsonDocument
      {
        ["_id"] = "$source",
        ["chunks"] = new BsonDocument("$sum", 1),
        ["totalLen"] = new BsonDocument("$sum", "$len"),
        ["category"] = new BsonDocument("$first", "$category"),
        ["module"] = new BsonDocument("$first", "$module"),
        ["topic"] = new BsonDocument("$first", "$topic"),
        ["last"] = new BsonDocument("$max", "$createdAt"),
      })
      .Sort(new BsonDocument("last", -1))
      .AppendStage<BsonDocument>(new BsonDocument("$facet", new BsonDocument
      {
        ["items"] = new BsonArray
        {
          new BsonDocument("$skip", (page - 1) * pageSize),
          new BsonDocument("$limit", pageSize),
        },
        ["total"] = new BsonArray { new BsonDocument("$count", "n") },
      }))
      .FirstOrDefaultAsync(ct);

    var items = facet?["items"].AsBsonArray.OfType<BsonDocument>().ToList() ?? [];
    var total = facet?["total"].AsBsonArray.OfType<BsonDocument>().FirstOrDefault()?["n"].ToInt64() ?? 0;

    var categories = await _documents.Aggregate()
      .Match(scope)
      .Group(new BsonDocument
      {
        ["_id"] = new BsonDocument { ["c"] = "$category", ["s"] = "$source" },
      })
      .Group(new BsonDocument { ["_id"] = "$_id.c", ["n"] = new BsonDocument("$sum", 1) })
      .ToListAsync(ct);

    return new RagDocumentsPageDto(
      items.Select(d => new RagDocumentListItemDto(
        d["_id"].IsBsonNull ? "?" : d["_id"].AsString,
        Str(d, "category") ?? NoCategory,
        Str(d, "module"),
        Str(d, "topic"),
        Int(d, "chunks"),
        d.GetValue("totalLen", 0).ToInt64(),
        Date(d, "last") ?? DateTime.MinValue)).ToList(),
      total,
      MergeCategories(categories.Select(c => (
        c.GetValue("_id", BsonNull.Value) is { IsString: true } id ? id.AsString : (string?)null,
        c["n"].ToInt64()))));
  }

  public async Task<RagDocumentDetailDto?> GetDocumentAsync(string source, CancellationToken ct = default)
  {
    var docs = await _documents
      .Find(Builders<BsonDocument>.Filter.Eq("source", source) & await ProjectScopeFilterAsync("metadata.projectId", ct))
      .Project(Builders<BsonDocument>.Projection.Exclude("embedding"))
      .ToListAsync(ct);
    if (docs.Count == 0) return null;

    var chunks = docs
      .Select(d => new
      {
        Index = int.TryParse(Meta(d, "chunkIndex"), out var i) ? i : 0,
        Content = Str(d, "content") ?? string.Empty,
      })
      .OrderBy(c => c.Index)
      .Select(c => new RagChunkContentDto(c.Index, c.Content))
      .ToList();

    var first = docs[0];
    return new RagDocumentDetailDto(
      source,
      Str(first, "category") ?? "(sem categoria)",
      Meta(first, "module"),
      Meta(first, "topic"),
      docs.Max(d => Date(d, "createdAt")) ?? DateTime.MinValue,
      chunks);
  }

  public async Task<IReadOnlyList<FolderSourceDto>> ListFolderSourcesAsync(CancellationToken ct = default)
  {
    var docs = await _folderSources.Find(await ProjectScopeFilterAsync("projectId", ct))
      .Sort(Builders<BsonDocument>.Sort.Ascending("path"))
      .ToListAsync(ct);

    return docs.Select(d => new FolderSourceDto(
      IdOf(d),
      Str(d, "path") ?? "?",
      Str(d, "category") ?? "(sem categoria)",
      Str(d, "description"),
      d.GetValue("recursive", false).ToBoolean(),
      d.TryGetValue("extensions", out var ext) && ext.IsBsonArray
        ? ext.AsBsonArray.Select(e => e.AsString).ToList()
        : [],
      Date(d, "createdAt") ?? DateTime.MinValue)).ToList();
  }





  /// <summary>_id em CSUUID (BinData) ou ObjectId — devolve string estavel.</summary>
  private static string IdOf(BsonDocument d)
  {
    var id = d["_id"];
    if (id.IsBsonBinaryData)
    {
#pragma warning disable CS0618
      return id.AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy).ToString();
#pragma warning restore CS0618
    }
    return id.ToString() ?? "?";
  }

  /// <summary>Filtro por _id aceitando Guid (CSUUID) ou ObjectId.</summary>
  private static FilterDefinition<BsonDocument>? IdFilter(string id)
  {
    if (Guid.TryParse(id, out var guid))
      return Builders<BsonDocument>.Filter.Eq("_id", new BsonBinaryData(guid, GuidRepresentation.CSharpLegacy));
    if (ObjectId.TryParse(id, out var oid))
      return Builders<BsonDocument>.Filter.Eq("_id", oid);
    return null;
  }

  private static string? Str(BsonDocument d, string key)
    => d.TryGetValue(key, out var v) && v.IsString && v.AsString.Length > 0 ? v.AsString : null;

  private static string? Meta(BsonDocument d, string key)
    => d.TryGetValue("metadata", out var m) && m.IsBsonDocument ? Str(m.AsBsonDocument, key) : null;

  private static int Int(BsonDocument d, string key)
    => d.TryGetValue(key, out var v) && v.IsNumeric ? v.ToInt32() : 0;

  private static double? Dbl(BsonDocument d, string key)
    => d.TryGetValue(key, out var v) && v.IsNumeric ? v.ToDouble() : null;

  private static DateTime? Date(BsonDocument d, string key)
    => d.TryGetValue(key, out var v) && v.IsValidDateTime ? v.ToUniversalTime() : null;
}
