using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Shared.IO;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.RAG.Indexing;

public class FolderDocumentIndexer : IRagDocumentIndexer
{
  private readonly IMongoCollection<RAGFolderSource> _sourcesCollection;
  private readonly IMongoCollection<RAGDocument> _documentsCollection;
  private readonly IDocumentIndexer _documentIndexer;
  private readonly RagChunkingSettings _settings;
  private readonly IConfiguration _configuration;
  private readonly ILogger<FolderDocumentIndexer> _logger;

  private IReadOnlyDictionary<string, Guid> _slugToProjectId = new Dictionary<string, Guid>();
  private IReadOnlyDictionary<string, Guid> _issueToProjectId = new Dictionary<string, Guid>();
  private IReadOnlyDictionary<string, (string Hash, bool Complete, string SourceVersion)> _fileVersions =
    new Dictionary<string, (string, bool, string)>();

  public FolderDocumentIndexer(
    IMongoDatabase database,
    IDocumentIndexer documentIndexer,
    IOptions<RagChunkingSettings> settings,
    IConfiguration configuration,
    ILogger<FolderDocumentIndexer> logger)
  {
    _sourcesCollection = database.GetCollection<RAGFolderSource>("rag_folder_sources");
    _documentsCollection = database.GetCollection<RAGDocument>("rag_documents");
    _documentIndexer = documentIndexer;
    _settings = settings.Value;
    _configuration = configuration;
    _logger = logger;
  }

  public async Task<DocumentKnowledgeIndexResult> IndexAsync(
    DocumentKnowledgeIndexRequest request,
    CancellationToken ct = default)
  {
    var warnings = new List<string>();
    var indexedCategories = new List<string>();

    if (!_settings.EnableDocumentIndexing)
    {
      warnings.Add("Document indexing disabled by configuration.");
      return new DocumentKnowledgeIndexResult(0, 0, 0, indexedCategories, warnings);
    }

    var basePath = ResolveBasePath();
    if (string.IsNullOrWhiteSpace(basePath) || !Directory.Exists(basePath))
    {
      warnings.Add($"RAG base path not found: '{basePath}'.");
      return new DocumentKnowledgeIndexResult(0, 0, 0, indexedCategories, warnings);
    }

    var categoryFilter = request.Categories?
      .Where(x => !string.IsNullOrWhiteSpace(x))
      .Select(x => x.Trim())
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    _slugToProjectId = await LoadSlugToProjectIdAsync(ct);
    _issueToProjectId = await LoadIssueToProjectIdAsync(ct);
    _fileVersions = await LoadFileVersionsAsync(ct);

    var sources = await _sourcesCollection
      .Find(FilterDefinition<RAGFolderSource>.Empty)
      .ToListAsync(ct);
    if (request.ProjectId is Guid requestedId)
    {
      var slug = _slugToProjectId.FirstOrDefault(p => p.Value == requestedId).Key;
      if (string.IsNullOrWhiteSpace(slug)) throw new InvalidOperationException("Projeto da indexacao nao cadastrado.");
      sources = sources.Where(s => s.IsShared || s.ProjectSlug == slug
        || s.Path.Replace('\\', '/').StartsWith($".ai/{slug}/", StringComparison.OrdinalIgnoreCase)
        || s.Path.Replace('\\', '/').StartsWith($"data/{slug}/", StringComparison.OrdinalIgnoreCase)).ToList();
    }

    if (categoryFilter is not null && categoryFilter.Count > 0)
    {
      sources = sources
        .Where(source => categoryFilter.Contains(source.Category) || categoryFilter.Contains(source.Path))
        .ToList();
    }

    var totalFiles = 0;
    var totalChunks = 0;
    var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var source in sources)
    {
      ct.ThrowIfCancellationRequested();
      var sourceSlug = source.ProjectSlug ?? ResolveProjectScope(source.Path.TrimEnd('/') + "/_").FirstOrDefault();
      if (!source.IsShared && (sourceSlug is null || !_slugToProjectId.ContainsKey(sourceSlug)))
      {
        warnings.Add($"Fonte sem projeto cadastrado: '{source.Path}'. Cadastre ProjectSlug ou marque compartilhamento explicito.");
        continue;
      }

      var sourcePath = Path.Combine(basePath, source.Path.Replace('/', Path.DirectorySeparatorChar));
      if (!Directory.Exists(sourcePath))
      {
        warnings.Add($"Documentation source '{source.Category}' not found at '{sourcePath}'.");
        continue;
      }

      var searchOption = source.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
      var files = source.Extensions
        .SelectMany(extension => SafeGetFiles(sourcePath, $"*{extension}", searchOption))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Where(file => MatchesSourcePatterns(source, sourcePath, file))
        .ToList();

      var sourceFileCount = 0;
      var sourceChunkCount = 0;

      foreach (var file in files)
      {
        ct.ThrowIfCancellationRequested();
        if (!seenFiles.Add(file)) continue;

        var content = await SafeReadFileAsync(file, ct);
        if (string.IsNullOrWhiteSpace(content))
          continue;

        if (_settings.MaxFileChars > 0 && content.Length > _settings.MaxFileChars)
        {
          warnings.Add($"Documento limitado por MaxFileChars: '{Path.GetRelativePath(basePath, file)}' ({content.Length} caracteres). Reindexacao parcial.");
          content = content[.._settings.MaxFileChars];
        }

        var relativePath = Path.GetRelativePath(basePath, file).Replace('\\', '/');

        if (Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase) &&
            relativePath.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
          continue;

        var fileHash = ComputeHash(content);

        if (!request.ForceFullReindex && await IsFileUpToDateAsync(relativePath, fileHash, SourceVersion(relativePath, source), ct))
          continue;

        var chunks = BuildChunks(relativePath, source, content, fileHash);
        if (chunks.Count == 0)
          continue;

        var newIds = await _documentIndexer.IndexBatchAsync(chunks, relativePath, source.Category, ct);
        if (newIds.Count != chunks.Count)
          throw new InvalidOperationException($"Indexacao incompleta de '{relativePath}'. Versao anterior preservada.");

        await _documentsCollection.DeleteManyAsync(
          Builders<RAGDocument>.Filter.And(
            Builders<RAGDocument>.Filter.Eq(x => x.Source, relativePath),
            Builders<RAGDocument>.Filter.Eq("metadata.indexer", "filesystem-docs"),
            Builders<RAGDocument>.Filter.Nin(x => x.Id, newIds)),
          ct);

        sourceFileCount++;
        sourceChunkCount += chunks.Count;
        _logger.LogInformation("Documento indexado. Source={Source} Chunks={Chunks}", relativePath, chunks.Count);
      }

      if (sourceFileCount == 0 && sourceChunkCount == 0)
        continue;

      indexedCategories.Add(source.Category);
      totalFiles += sourceFileCount;
      totalChunks += sourceChunkCount;
    }

    var removed = warnings.Count == 0 && sources.Count > 0 && (categoryFilter is null || categoryFilter.Count == 0)
      ? await RemoveMissingFileChunksAsync(basePath, request.ProjectId, ct) : 0;
    return new DocumentKnowledgeIndexResult(
      indexedCategories.Count,
      totalFiles,
      totalChunks,
      indexedCategories,
      warnings,
      removed);
  }

  private async Task<long> RemoveMissingFileChunksAsync(string basePath, Guid? projectId, CancellationToken ct)
  {
    var filter = Builders<RAGDocument>.Filter.Eq("metadata.indexer", "filesystem-docs");
    if (projectId is Guid owner) filter &= Builders<RAGDocument>.Filter.Eq("metadata.projectId", owner.ToString());
    var paths = await (await _documentsCollection.DistinctAsync(d => d.Source, filter, cancellationToken: ct)).ToListAsync(ct);
    var root = Path.GetFullPath(basePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
    var missing = new List<string>();
    foreach (var relative in paths)
    {
      ct.ThrowIfCancellationRequested();
      if (Path.IsPathRooted(relative)) continue;
      var resolved = Path.GetFullPath(Path.Combine(root, relative));
      if (resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) && !File.Exists(resolved))
        missing.Add(relative);
    }
    if (missing.Count == 0) return 0;
    var result = await _documentsCollection.DeleteManyAsync(filter & Builders<RAGDocument>.Filter.In(d => d.Source, missing), ct);
    _logger.LogInformation("Referencias obsoletas removidas do indice. Files={Files} Chunks={Chunks}", missing.Count, result.DeletedCount);
    return result.DeletedCount;
  }

  /// <summary>
  /// Applies the optional include/exclude glob patterns of a folder source to a file.
  /// Include patterns (when present) must match at least once; exclude patterns veto
  /// the file when any of them matches.
  /// </summary>
  /// <param name="source">The folder source with the pattern configuration.</param>
  /// <param name="sourcePath">Absolute path of the source folder.</param>
  /// <param name="file">Absolute path of the candidate file.</param>
  /// <returns>True when the file should be indexed.</returns>
  internal static bool MatchesSourcePatterns(RAGFolderSource source, string sourcePath, string file)
  {
    if (source.IncludePatterns.Count == 0 && source.ExcludePatterns.Count == 0)
      return true;

    var fileName = Path.GetFileName(file);
    var relativeToSource = Path.GetRelativePath(sourcePath, file).Replace('\\', '/');

    if (source.ExcludePatterns.Any(pattern => MatchesGlob(pattern, fileName, relativeToSource)))
      return false;

    return source.IncludePatterns.Count == 0 ||
           source.IncludePatterns.Any(pattern => MatchesGlob(pattern, fileName, relativeToSource));
  }

  /// <summary>
  /// Matches a simple glob (* and ? wildcards, case-insensitive). Patterns containing
  /// "/" are evaluated against the source-relative path; the remaining ones against
  /// the file name.
  /// </summary>
  /// <param name="pattern">Glob pattern.</param>
  /// <param name="fileName">File name of the candidate.</param>
  /// <param name="relativeToSource">Path of the candidate relative to the source folder.</param>
  /// <returns>True when the glob matches.</returns>
  private static bool MatchesGlob(string pattern, string fileName, string relativeToSource)
  {
    if (string.IsNullOrWhiteSpace(pattern))
      return false;

    var target = pattern.Contains('/') ? relativeToSource : fileName;
    var regexPattern = $"^{Regex.Escape(pattern.Trim()).Replace(@"\*", ".*").Replace(@"\?", ".")}$";
    return Regex.IsMatch(target, regexPattern, RegexOptions.IgnoreCase);
  }

  private Task<bool> IsFileUpToDateAsync(string relativePath, string fileHash, string sourceVersion, CancellationToken ct)
  {
    ct.ThrowIfCancellationRequested();
    return Task.FromResult(_fileVersions.TryGetValue(relativePath, out var version)
      && version.Complete && version.Hash == fileHash && version.SourceVersion == sourceVersion);
  }

  private string SourceVersion(string relativePath, RAGFolderSource source)
  {
    var slug = source.IsShared ? "_shared" : source.ProjectSlug?.ToLowerInvariant()
      ?? ResolveProjectScope(relativePath).FirstOrDefault() ?? string.Empty;
    return ComputeHash(new BsonDocument
    {
      { "category", source.Category }, { "shared", source.IsShared }, { "projectScope", slug },
      { "projectId", _slugToProjectId.TryGetValue(slug, out var projectId) ? projectId.ToString() : string.Empty },
      { "sourceProjectId", source.ProjectId ?? string.Empty }
    }.ToJson());
  }

  private async Task<IReadOnlyDictionary<string, (string Hash, bool Complete, string SourceVersion)>> LoadFileVersionsAsync(CancellationToken ct)
  {
    BsonDocument[] pipeline =
    [
      new("$match", new BsonDocument("metadata.indexer", "filesystem-docs")),
      new("$project", new BsonDocument
      {
        { "source", 1 }, { "hash", "$metadata.fileHash" }, { "expected", "$metadata.chunkCount" },
        { "sourceVersion", new BsonDocument("$ifNull", new BsonArray { "$metadata.sourceVersion", string.Empty }) },
        { "dimensions", new BsonDocument("$size", new BsonDocument("$ifNull", new BsonArray { "$embedding", new BsonArray() })) }
      }),
      new("$group", new BsonDocument
      {
        { "_id", "$source" }, { "hashes", new BsonDocument("$addToSet", "$hash") },
        { "expected", new BsonDocument("$addToSet", "$expected") }, { "count", new BsonDocument("$sum", 1) },
        { "dimensions", new BsonDocument("$min", "$dimensions") },
        { "sourceVersions", new BsonDocument("$addToSet", "$sourceVersion") }
      })
    ];
    var versions = await _documentsCollection.Aggregate<BsonDocument>(pipeline, cancellationToken: ct).ToListAsync(ct);
    return versions.ToDictionary(d => d["_id"].AsString, d =>
    {
      var hashes = d["hashes"].AsBsonArray;
      var expected = d["expected"].AsBsonArray;
      var sourceVersions = d["sourceVersions"].AsBsonArray;
      var complete = hashes.Count == 1 && expected.Count == 1 && sourceVersions.Count == 1
        && int.TryParse(expected[0].ToString(), out var count) && count == d["count"].ToInt32()
        && d["dimensions"].ToInt32() == EmbeddingDimensions.Default;
      return (hashes.Count == 1 ? hashes[0].AsString : string.Empty, complete,
        sourceVersions.Count == 1 ? sourceVersions[0].AsString : string.Empty);
    }, StringComparer.OrdinalIgnoreCase);
  }

  private static readonly Regex HeadingRegex = new(@"^(#{1,6})\s+(.*)$", RegexOptions.Compiled);
  private static readonly Regex HeaderFieldRegex =
    new(@"^\**\s*(?<key>[^:*]+?)\s*:\s*\**\s*(?<val>.+?)\s*\**\s*$", RegexOptions.Compiled);

  private List<(string Content, Dictionary<string, string> Metadata)> BuildChunks(
    string relativePath,
    RAGFolderSource source,
    string content,
    string fileHash)
  {
    var normalized = content.Replace("\r\n", "\n", StringComparison.Ordinal);
    var (title, header, body) = SplitHeader(normalized, relativePath);
    var (docType, tier) = InferDocType(relativePath, header);
    var identifiers = ExtractIdentifiers(normalized);

    var freshUntil = DateTime.UtcNow.AddDays(45);
    var moduleScope = ResolveModuleScope(relativePath);
    var projectScope = source.IsShared ? new[] { "_shared" } : !string.IsNullOrWhiteSpace(source.ProjectSlug)
      ? new[] { source.ProjectSlug.ToLowerInvariant() } : ResolveProjectScope(relativePath);
    var projectId = ResolveProjectId(relativePath, header);
    if (projectScope.Count == 1 && _slugToProjectId.TryGetValue(projectScope.First(), out var sourceProjectId))
      projectId = sourceProjectId;
    if (source.IsShared) projectId = null;

    var sections = SectionByHeadings(body);
    var composed = ComposeSectionChunks(title, sections);

    var result = new List<(string, Dictionary<string, string>)>();
    for (var index = 0; index < composed.Count; index++)
    {
      var chunk = composed[index];
      var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
      {
        ["indexer"] = "filesystem-docs",
        ["fileHash"] = fileHash,
        ["relativePath"] = relativePath,
        ["chunkIndex"] = index.ToString(CultureInfo.InvariantCulture),
        ["chunkCount"] = composed.Count.ToString(CultureInfo.InvariantCulture),
        ["charStart"] = chunk.CharStart.ToString(CultureInfo.InvariantCulture),
        ["projectScope"] = string.Join(',', projectScope),
        ["projectId"] = projectId?.ToString() ?? string.Empty,
        ["shared"] = source.IsShared ? "true" : "false",
        ["sourceVersion"] = SourceVersion(relativePath, source),
        ["moduleScope"] = string.Join(',', moduleScope),
        ["confidence"] = "0.86",
        ["freshUntil"] = freshUntil.ToString("O"),
        ["category"] = source.Category,
        ["title"] = title,
        ["breadcrumb"] = chunk.Breadcrumb,
        ["section"] = chunk.Section,
        ["sectionLevel"] = chunk.SectionLevel.ToString(CultureInfo.InvariantCulture),
        ["sectionPath"] = chunk.SectionPath,
        ["docType"] = docType,
        ["tier"] = tier.ToString(CultureInfo.InvariantCulture)
      };

      if (header.TryGetValue("sourceUrl", out var url)) metadata["sourceUrl"] = url;
      if (header.TryGetValue("issue", out var issue)) metadata["issue"] = issue;
      if (header.TryGetValue("updatedAt", out var updated)) metadata["updatedAt"] = updated;
      if (header.TryGetValue("status", out var status)) metadata["status"] = status;
      if (!string.IsNullOrWhiteSpace(identifiers)) metadata["identifiers"] = identifiers;

      var chunkContent = string.IsNullOrWhiteSpace(chunk.Breadcrumb)
        ? chunk.Text
        : $"{chunk.Breadcrumb}\n\n{chunk.Text}";

      result.Add((chunkContent, metadata));
    }

    return result;
  }

  private static (string Title, Dictionary<string, string> Header, string Body) SplitHeader(
    string normalized,
    string relativePath)
  {
    var lines = normalized.Split('\n');
    var titleIndex = Array.FindIndex(
      lines,
      l => l.TrimStart().StartsWith("# ", StringComparison.Ordinal));
    var title = titleIndex >= 0
      ? StripInlineMarkup(HeadingRegex.Match(lines[titleIndex]).Groups[2].Value).Trim()
      : Path.GetFileNameWithoutExtension(relativePath);

    var headerStart = titleIndex >= 0 ? titleIndex + 1 : 0;
    var dashIndex = -1;
    for (var i = headerStart; i < lines.Length; i++)
    {
      var trimmed = lines[i].Trim();
      if (trimmed.Length >= 3 && trimmed.All(c => c == '-'))
      {
        dashIndex = i;
        break;
      }

      if (HeadingRegex.IsMatch(lines[i]))
        break;
    }

    var header = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    var headerEnd = dashIndex >= 0 ? dashIndex : headerStart;
    for (var i = headerStart; i < headerEnd; i++)
      ParseHeaderField(lines[i], header);

    var bodyStart = dashIndex >= 0 ? dashIndex + 1 : headerStart;
    var body = string.Join('\n', lines.Skip(bodyStart));
    return (title, header, body);
  }

  private static void ParseHeaderField(string line, Dictionary<string, string> header)
  {
    var match = HeaderFieldRegex.Match(line.Trim());
    if (!match.Success)
      return;

    var key = StripInlineMarkup(match.Groups["key"].Value).Trim();
    var value = StripInlineMarkup(match.Groups["val"].Value).Trim();
    if (key.Length == 0 || value.Length == 0)
      return;

    var normalizedKey = NormalizeText(key);
    if (normalizedKey.Contains("FONTE URL") && value.Contains("http", StringComparison.OrdinalIgnoreCase))
      header["sourceUrl"] = value;
    else if (normalizedKey == "FONTE" && value.Contains("http", StringComparison.OrdinalIgnoreCase))
      header["sourceUrl"] = value;
    else if (normalizedKey.StartsWith("TIPO DE DOCUMENTO", StringComparison.Ordinal))
      header["tipoDoc"] = value;
    else if (normalizedKey == "ISSUE")
      header["issue"] = value;
    else if (normalizedKey.StartsWith("ULTIMA ATUALIZ", StringComparison.Ordinal) || normalizedKey == "DATA")
      header["updatedAt"] = value;
    else if (normalizedKey == "STATUS")
      header["status"] = value;
  }

  private sealed record DocSection(int Level, string Heading, string H1Context, string H2Context, string Body);

  /// <summary>
  /// Quebra o corpo por cabecalho markdown. Niveis 1 a 3 abrem secao propria; de 4 em diante
  /// o cabecalho e rebaixado para dentro do corpo da secao corrente.
  ///
  /// <para>O nivel 3 passou a abrir secao na RIC-253: em spec e refinamento, subtitulos como
  /// <c>### Fora de Escopo</c> ou <c>### Criterios de Aceite</c> carregam a distincao que a
  /// busca precisa. Antes viravam uma linha no meio do texto do <c>##</c> pai e nao havia como
  /// filtrar por eles.</para>
  /// </summary>
  /// <param name="body">Corpo do documento, sem o cabecalho de metadados.</param>
  /// <returns>As secoes na ordem em que aparecem.</returns>
  private static List<DocSection> SectionByHeadings(string body)
  {
    var lines = body.Split('\n');
    var sections = new List<DocSection>();
    var buffer = new StringBuilder();
    string? currentHeading = null;
    var currentLevel = 0;
    string? currentH1 = null;
    string? currentH2 = null;

    void Flush()
    {
      var text = buffer.ToString().Trim();
      if (currentHeading is not null || text.Length > 0)
        sections.Add(new DocSection(
          currentLevel,
          currentHeading ?? string.Empty,
          currentH1 ?? string.Empty,
          currentLevel >= 3 ? currentH2 ?? string.Empty : string.Empty,
          text));
      buffer.Clear();
    }

    foreach (var line in lines)
    {
      var match = HeadingRegex.Match(line);
      if (match.Success)
      {
        var level = match.Groups[1].Value.Length;
        var heading = StripInlineMarkup(match.Groups[2].Value).Trim();

        if (level <= 3)
        {
          Flush();
          currentHeading = heading;
          currentLevel = level;
          if (level == 1)
          {
            currentH1 = heading;
            currentH2 = null;
          }
          else if (level == 2)
          {
            currentH2 = heading;
          }
          continue;
        }

        if (heading.Length > 0)
          buffer.AppendLine($"{heading}:");
        continue;
      }

      buffer.AppendLine(line);
    }

    Flush();
    return sections;
  }

  /// <summary>Um chunk pronto: o texto, a trilha de cabecalhos e a secao que o originou.</summary>
  /// <param name="Breadcrumb">Trilha "titulo / H1 / H2 / H3" usada como prefixo do conteudo.</param>
  /// <param name="Text">Texto do chunk.</param>
  /// <param name="Section">Cabecalho da secao, isolado — vira metadado filtravel.</param>
  /// <param name="SectionLevel">Nivel do cabecalho (1, 2 ou 3); 0 quando o trecho nao tem.</param>
  /// <param name="SectionPath">Hierarquia completa da secao, separada por " > ".</param>
  /// <param name="CharStart">Posicao inicial da janela dentro da secao.</param>
  private sealed record ComposedChunk(
    string Breadcrumb,
    string Text,
    string Section,
    int SectionLevel,
    string SectionPath,
    int CharStart);

  /// <summary>
  /// Monta os chunks de um documento. Cada secao vira uma ou mais janelas de
  /// <see cref="RagChunkingSettings.ChunkChars"/> caracteres avancando de
  /// <see cref="RagChunkingSettings.ChunkStride"/> em <c>ChunkStride</c>.
  ///
  /// <para>A janela e aplicada DENTRO da secao, nunca atravessando o cabecalho seguinte. Duas
  /// razoes: o metadado de secao continua verdadeiro em todo chunk, e a sobreposicao nao cola o
  /// fim de "Fora de Escopo" no comeco de "Criterios de Aceite" — emenda que produziria um
  /// trecho que nao existe no documento.</para>
  ///
  /// <para>Secoes menores que a janela viram um chunk so; as muito curtas
  /// (&lt; <c>MinChunkChars</c>) continuam sendo absorvidas pela anterior, senao o indice enche
  /// de fragmentos de uma linha que casam com tudo e informam nada.</para>
  /// </summary>
  /// <param name="title">Titulo do documento.</param>
  /// <param name="sections">Secoes extraidas do corpo.</param>
  /// <returns>Os chunks na ordem do documento.</returns>
  private List<ComposedChunk> ComposeSectionChunks(string title, List<DocSection> sections)
  {
    var units = new List<ComposedChunk>();
    foreach (var section in sections)
    {
      if (IsTocHeading(section.Heading) || IsReferencesHeading(section.Heading) || IsIdentifiersHeading(section.Heading))
        continue;

      var text = section.Body.Trim();
      var heading = section.Heading.Trim();
      if (heading.Length == 0 && Meaningful(text) == 0)
        continue;

      var crumbs = new List<string>();
      if (!string.IsNullOrWhiteSpace(title))
        crumbs.Add(title);
      if (section.Level >= 2 && !string.IsNullOrWhiteSpace(section.H1Context) &&
          !string.Equals(section.H1Context, title, StringComparison.OrdinalIgnoreCase))
        crumbs.Add(section.H1Context);
      if (section.Level >= 3 && !string.IsNullOrWhiteSpace(section.H2Context))
        crumbs.Add(section.H2Context);
      if (heading.Length > 0 && !string.Equals(heading, title, StringComparison.OrdinalIgnoreCase))
        crumbs.Add(heading);

      var breadcrumb = string.Join(" / ", crumbs.Distinct(StringComparer.OrdinalIgnoreCase));

      var pathParts = new List<string>();
      if (!string.IsNullOrWhiteSpace(section.H1Context)) pathParts.Add(section.H1Context);
      if (section.Level >= 3 && !string.IsNullOrWhiteSpace(section.H2Context)) pathParts.Add(section.H2Context);
      if (heading.Length > 0) pathParts.Add(heading);
      var sectionPath = string.Join(" > ", pathParts.Distinct(StringComparer.OrdinalIgnoreCase));

      units.Add(new ComposedChunk(breadcrumb, text, heading, section.Level, sectionPath, 0));
    }

    var chunks = new List<ComposedChunk>();
    var i = 0;
    while (i < units.Count)
    {
      var current = units[i];
      var builder = new StringBuilder(current.Text);
      var j = i + 1;

      var floor = Math.Max(_settings.MinChunkChars, _settings.TargetChunkChars);

      while (Meaningful(builder.ToString()) < floor && j < units.Count)
      {
        var next = WithHeading(units[j]);
        if (builder.Length + next.Length + 2 > _settings.MaxChunkChars)
          break;
        builder.Append("\n\n").Append(next);
        j++;
      }

      var merged = builder.ToString().Trim();

      if (Meaningful(merged) < _settings.MinChunkChars)
      {
        if (chunks.Count > 0 && Meaningful(merged) > 0 &&
            chunks[^1].Text.Length + merged.Length + 2 <= _settings.MaxChunkChars)
        {
          chunks[^1] = chunks[^1] with { Text = $"{chunks[^1].Text}\n\n{merged}" };
        }

        i = j;
        continue;
      }

      foreach (var (text, start) in SplitIntoWindows(merged))
        chunks.Add(current with { Text = text, CharStart = start });

      i = j;
    }

    return chunks;
  }

  /// <summary>
  /// Fatia um texto em janelas sobrepostas, devolvendo cada janela com a posicao onde comeca.
  /// Com a janela desligada, ou com texto menor que uma janela, devolve o texto inteiro —
  /// respeitando o teto de <c>MaxChunkChars</c> pela quebra por paragrafo de antes.
  /// </summary>
  /// <param name="text">Texto da secao.</param>
  /// <returns>Pares (janela, posicao inicial).</returns>
  private IEnumerable<(string Text, int Start)> SplitIntoWindows(string text)
  {
    if (!_settings.UseSlidingWindow || _settings.ChunkChars <= 0)
    {
      if (text.Length > _settings.MaxChunkChars)
      {
        foreach (var part in SplitByParagraph(text, _settings.MaxChunkChars))
          yield return (part, 0);
      }
      else
      {
        yield return (text, 0);
      }
      yield break;
    }

    var window = _settings.ChunkChars;
    var stride = _settings.ChunkStride > 0 ? _settings.ChunkStride : window;

    if (text.Length <= window)
    {
      yield return (text, 0);
      yield break;
    }

    for (var start = 0; start < text.Length; start += stride)
    {
      var length = Math.Min(window, text.Length - start);
      var slice = text.Substring(start, length).Trim();

      if (Meaningful(slice) >= _settings.MinChunkChars)
        yield return (slice, start);

      if (start + window >= text.Length)
        yield break;
    }
  }

  /// <summary>
  /// Approximate number of characters replicated from the end of a chunk into the
  /// beginning of the next contiguous chunk, so context is not lost at chunk borders.
  /// </summary>
  private const int ChunkOverlapChars = 200;

  private static IEnumerable<string> SplitByParagraph(string text, int maxChars)
  {
    var paragraphs = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
    var chunks = new List<string>();
    var current = new StringBuilder();
    var overlapSeed = string.Empty;

    void FlushCurrent()
    {
      var flushed = current.ToString().Trim();
      current.Clear();
      if (flushed.Length > 0 && !string.Equals(flushed, overlapSeed, StringComparison.Ordinal))
        chunks.Add(flushed);

      overlapSeed = chunks.Count > 0 ? TakeOverlapTail(chunks[^1]) : string.Empty;
      if (overlapSeed.Length > 0)
        current.Append(overlapSeed);
    }

    foreach (var paragraph in paragraphs)
    {
      var prepared = paragraph.Trim();
      if (prepared.Length == 0)
        continue;

      if (prepared.Length > maxChars)
      {
        FlushCurrent();
        current.Clear();

        foreach (var slice in SplitByLine(prepared, maxChars))
          chunks.Add(slice);

        overlapSeed = TakeOverlapTail(chunks[^1]);
        if (overlapSeed.Length > 0)
          current.Append(overlapSeed);
        continue;
      }

      if (current.Length > 0 && current.Length + prepared.Length + 2 > maxChars)
        FlushCurrent();

      if (current.Length > 0)
        current.Append("\n\n");
      current.Append(prepared);
    }

    var remainder = current.ToString().Trim();
    if (remainder.Length > 0 && !string.Equals(remainder, overlapSeed, StringComparison.Ordinal))
      chunks.Add(remainder);

    return chunks;
  }

  /// <summary>
  /// Extracts the trailing ~<see cref="ChunkOverlapChars"/> characters of a chunk,
  /// starting at a whitespace boundary to avoid cutting words. Chunks shorter than
  /// the overlap window produce no overlap (it would duplicate the whole chunk).
  /// </summary>
  /// <param name="chunk">The emitted chunk.</param>
  /// <returns>The overlap seed for the next chunk, or an empty string.</returns>
  private static string TakeOverlapTail(string chunk)
  {
    if (chunk.Length <= ChunkOverlapChars)
      return string.Empty;

    var tail = chunk[^ChunkOverlapChars..];
    var boundary = tail.IndexOfAny(new[] { ' ', '\n', '\t' });
    if (boundary >= 0 && boundary + 1 < tail.Length)
      tail = tail[(boundary + 1)..];

    return tail.Trim();
  }

  private static IEnumerable<string> SplitByLine(string text, int maxChars)
  {
    var current = new StringBuilder();
    foreach (var line in text.Split('\n'))
    {
      if (current.Length > 0 && current.Length + line.Length + 1 > maxChars)
      {
        yield return current.ToString().Trim();
        current.Clear();
      }

      if (current.Length > 0)
        current.Append('\n');
      current.Append(line);
    }

    if (current.Length > 0)
      yield return current.ToString().Trim();
  }

  private static string ExtractIdentifiers(string normalized)
  {
    var collecting = false;
    var items = new List<string>();
    foreach (var line in normalized.Split('\n'))
    {
      var headingMatch = HeadingRegex.Match(line);
      if (headingMatch.Success)
      {
        collecting = IsIdentifiersHeading(StripInlineMarkup(headingMatch.Groups[2].Value).Trim());
        continue;
      }

      if (!collecting)
        continue;

      var trimmed = line.Trim();
      if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal))
        items.Add(trimmed[2..].Trim('`', ' ', '"'));
    }

    return string.Join(", ", items.Where(x => x.Length > 0).Distinct());
  }

  private static (string DocType, int Tier) InferDocType(
    string relativePath,
    Dictionary<string, string> header)
  {
    var path = relativePath.Replace('\\', '/').ToLowerInvariant();
    var name = Path.GetFileNameWithoutExtension(path);

    if (path.Contains("/business-rules/"))
      return ("business-rule", 1);
    if (header.TryGetValue("tipoDoc", out var tipo) && NormalizeText(tipo).Contains("REGRA DE NEGOCIO"))
      return ("business-rule", 1);
    if (name is "spec" || name.EndsWith("-spec", StringComparison.Ordinal))
      return ("spec", 1);
    if (name is "plan" || name.EndsWith("-plan", StringComparison.Ordinal))
      return ("plan", 1);
    if (name.Contains("lessons-learned"))
      return ("lessons", 1);
    if (path.Contains("/.ai/_shared/instructions/"))
      return ("instructions", 1);
    if (name is "tasks" || name.EndsWith("-tasks", StringComparison.Ordinal))
      return ("tasks", 2);
    if (name.Contains("implementation"))
      return ("implementation", 2);
    if (path.Contains("/.ai/_shared/agents/") || name.Contains(".agent"))
      return ("agent", 2);
    if (name.Contains("ata-reuniao") || name.Contains("ata"))
      return ("meeting-notes", 3);
    if (name.Contains("aprovacao"))
      return ("approval", 3);
    if (name.Contains("entrega"))
      return ("delivery", 3);

    return ("doc", 2);
  }

  private static string StripInlineMarkup(string value)
    => value.Replace("**", string.Empty).Replace("__", string.Empty).Replace("`", string.Empty).Trim();
  /// <summary>
  /// Texto da secao com o proprio cabecalho na frente, para quando ela e absorvida por outra.
  ///
  /// <para>O cabecalho normalmente viaja no breadcrumb, que prefixa o chunk inteiro — util
  /// quando o chunk E uma secao. Ao juntar irmas, o breadcrumb do chunk passa a ser o da
  /// PRIMEIRA, e sem isto as demais entrariam como texto solto: o trecho recuperado teria duas
  /// secoes coladas sem dizer onde uma termina.</para>
  /// </summary>
  /// <param name="unit">Secao a ser absorvida.</param>
  /// <returns>O texto pronto para concatenar.</returns>
  private static string WithHeading(ComposedChunk unit)
    => string.IsNullOrWhiteSpace(unit.Section)
      ? unit.Text
      : $"{unit.Section}\n\n{unit.Text}";


  private static int Meaningful(string value)
    => value.Count(char.IsLetterOrDigit);

  private static string NormalizeText(string value)
  {
    var decomposed = value.Normalize(NormalizationForm.FormD);
    var builder = new StringBuilder(decomposed.Length);
    foreach (var c in decomposed)
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
        builder.Append(c);
    }

    return builder.ToString().Normalize(NormalizationForm.FormC).ToUpperInvariant().Trim();
  }

  private static bool IsTocHeading(string heading)
  {
    var n = NormalizeText(heading);
    return n is "CONTEUDO" or "INDICE" or "SUMARIO" or "CONTENTS" or "TABLE OF CONTENTS";
  }

  private static bool IsReferencesHeading(string heading)
  {
    var n = NormalizeText(heading);
    return n is "REFERENCIAS" or "REFERENCIA" or "REFERENCES";
  }

  private static bool IsIdentifiersHeading(string heading)
    => NormalizeText(heading).StartsWith("IDENTIFICADORES", StringComparison.Ordinal);

  private async Task<string> SafeReadFileAsync(string path, CancellationToken ct)
  {
    try
    {
      return await File.ReadAllTextAsync(path, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogDebug(ex, "Failed to read documentation file {Path}", path);
      return string.Empty;
    }
  }

  private IEnumerable<string> SafeGetFiles(string path, string pattern, SearchOption searchOption)
  {
    try
    {
      return Directory.EnumerateFiles(path, pattern, searchOption);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Failed to enumerate documentation files in {Path} with pattern {Pattern}", path, pattern);
      return Enumerable.Empty<string>();
    }
  }

  private string ResolveBasePath()
  {
    var configured = _configuration["RAG:BasePath"];
    if (!string.IsNullOrWhiteSpace(configured))
      return configured;

    var repoRoot = RepositoryRootLocator.TryLocate();
    return string.IsNullOrWhiteSpace(repoRoot)
      ? Directory.GetCurrentDirectory()
      : repoRoot;
  }

  private static IReadOnlyCollection<string> ResolveProjectScope(string relativePath)
  {
    var normalized = relativePath.Replace('\\', '/');
    var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length >= 3 && parts[0] is ".ai" or "data" && parts[1] is not ("_shared" or "out"))
    {
      return new[] { parts[1].ToLowerInvariant() };
    }

    return Array.Empty<string>();
  }

  /// <summary>
  /// RIC-95 — resolve o PROJETO (tenant) de um arquivo a partir da FONTE/path, nunca
  /// do conteudo. Ordem: (1) segmento `_shared` -> compartilhado (null); (2) slug de
  /// projeto no path (`.ai/{slug}/**` ou `data/{slug}/**`); (3) `data/out/{ISSUE}/**`
  /// -> atividade(ISSUE).projectId; (4) header `issue` -> atividade.projectId; senao
  /// null (compartilhado). Retorna null = conhecimento compartilhado (metodologia).
  /// </summary>
  private Guid? ResolveProjectId(string relativePath, IReadOnlyDictionary<string, string> header)
  {
    var parts = relativePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    if (parts.Length >= 2 && (parts[0] == ".ai" || parts[0] == "data"))
    {
      if (parts[1].Equals("_shared", StringComparison.OrdinalIgnoreCase))
        return null;
      if (_slugToProjectId.TryGetValue(parts[1].ToLowerInvariant(), out var bySlug))
        return bySlug;
    }

    if (parts.Length >= 3 && parts[0] == "data" && parts[1].Equals("out", StringComparison.OrdinalIgnoreCase)
        && _issueToProjectId.TryGetValue(parts[2].ToUpperInvariant(), out var byOut))
      return byOut;

    if (header.TryGetValue("issue", out var issue) && !string.IsNullOrWhiteSpace(issue)
        && _issueToProjectId.TryGetValue(issue.Trim().ToUpperInvariant(), out var byHeader))
      return byHeader;

    return null;
  }

  private async Task<IReadOnlyDictionary<string, Guid>> LoadSlugToProjectIdAsync(CancellationToken ct)
  {
    var col = _documentsCollection.Database.GetCollection<BsonDocument>("projects");
    var docs = await col.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(ct);
    var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
    foreach (var d in docs)
    {
      if (!d.Contains("slug") || !d["slug"].IsString) continue;
      if (TryBsonToGuid(d.GetValue("_id", BsonNull.Value)) is Guid id)
        map[d["slug"].AsString.Trim().ToLowerInvariant()] = id;
    }
    return map;
  }

  private async Task<IReadOnlyDictionary<string, Guid>> LoadIssueToProjectIdAsync(CancellationToken ct)
  {
    var col = _documentsCollection.Database.GetCollection<BsonDocument>("activities");
    var docs = await col.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(ct);
    var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
    foreach (var d in docs)
    {
      if (!d.Contains("code") || !d["code"].IsString) continue;
      if (TryBsonToGuid(d.GetValue("projectId", BsonNull.Value)) is Guid id)
        map[d["code"].AsString.Trim().ToUpperInvariant()] = id;
    }
    return map;
  }

  private static Guid? TryBsonToGuid(BsonValue value)
  {
    if (value is null || value.IsBsonNull) return null;
    if (value.BsonType == BsonType.Binary)
    {
      var bin = value.AsBsonBinaryData;
      try { return bin.ToGuid(GuidRepresentation.CSharpLegacy); }
      catch
      {
        try { return bin.ToGuid(GuidRepresentation.Standard); }
        catch { try { return bin.ToGuid(); } catch { return null; } }
      }
    }
    return value.IsString && Guid.TryParse(value.AsString, out var g) ? g : (Guid?)null;
  }

  private static IReadOnlyCollection<string> ResolveModuleScope(string relativePath)
  {
    return relativePath
      .Split('/', StringSplitOptions.RemoveEmptyEntries)
      .Take(3)
      .Select(part => part.ToLowerInvariant())
      .Distinct()
      .ToList();
  }

  private static string ComputeHash(string content)
  {
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
    return Convert.ToHexString(bytes);
  }

}
