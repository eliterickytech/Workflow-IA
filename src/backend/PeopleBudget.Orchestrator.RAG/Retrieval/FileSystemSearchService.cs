using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Retrieval;

public class FileSystemSearchService
{
  private readonly IMongoCollection<RAGFolderSource> _sourcesCollection;
  private readonly ILogger<FileSystemSearchService> _logger;
  private readonly string _basePath;

  public FileSystemSearchService(
    IMongoDatabase database,
    IConfiguration configuration,
    ILogger<FileSystemSearchService> logger)
  {
    _sourcesCollection = database.GetCollection<RAGFolderSource>("rag_folder_sources");
    _logger = logger;
    _basePath = configuration["RAG:BasePath"] ?? string.Empty;
  }

  public async Task<IReadOnlyList<RAGSearchResult>> SearchAsync(
    string query, int topK = 5, CancellationToken ct = default, IReadOnlyCollection<string>? projects = null)
  {
    if (string.IsNullOrEmpty(_basePath) || !Directory.Exists(_basePath))
    {
      _logger.LogWarning("RAG:BasePath não configurado ou diretório inexistente: {BasePath}", _basePath);
      return Array.Empty<RAGSearchResult>();
    }

    var sources = await _sourcesCollection
      .Find(FilterDefinition<RAGFolderSource>.Empty)
      .ToListAsync(ct);

    if (sources.Count == 0)
    {
      _logger.LogWarning("Nenhuma fonte RAG encontrada na coleção rag_folder_sources.");
      return Array.Empty<RAGSearchResult>();
    }

    var keywords = ExtractKeywords(query);
    var results = new List<(string Content, double Score, string Source, string Category)>();
    var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var source in sources)
    {
      var parts = source.Path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
      var owner = source.ProjectSlug ?? (parts.Length >= 2 && parts[0] is ".ai" or "data" && parts[1] is not ("_shared" or "out") ? parts[1] : null);
      if (projects is { Count: > 0 } && !source.IsShared && (owner is null || !projects.Contains(owner, StringComparer.OrdinalIgnoreCase))) continue;
      var fullPath = Path.Combine(_basePath, source.Path.Replace('/', Path.DirectorySeparatorChar));
      if (!Directory.Exists(fullPath))
      {
        _logger.LogDebug("Diretório não encontrado, ignorando: {Path}", fullPath);
        continue;
      }

      var searchOption = source.Recursive
        ? SearchOption.AllDirectories
        : SearchOption.TopDirectoryOnly;

      var files = source.Extensions
        .SelectMany(ext => SafeGetFiles(fullPath, $"*{ext}", searchOption))
        .Distinct()
        .ToList();

      foreach (var file in files)
      {
        ct.ThrowIfCancellationRequested();
        if (!Indexing.FolderDocumentIndexer.MatchesSourcePatterns(source, fullPath, file) || !seenFiles.Add(file)) continue;

        var content = await File.ReadAllTextAsync(file, ct);
        var score = CalculateRelevanceScore(content, keywords);

        if (score > 0)
        {
          var relativePath = Path.GetRelativePath(_basePath, file).Replace('\\', '/');
          results.Add((content, score, relativePath, source.Category));
        }
      }
    }

    return results
      .OrderByDescending(r => r.Score)
      .Take(topK)
      .Select(r => new RAGSearchResult(
        TruncateContent(r.Content, 2000),
        r.Score,
        r.Source,
        new Dictionary<string, string> { { "category", r.Category }, { "searchType", "filesystem" } }
      ))
      .ToList();
  }

  private static string[] ExtractKeywords(string query)
  {
    var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
      "a", "o", "e", "de", "da", "do", "em", "para", "com", "que", "um", "uma",
      "the", "and", "or", "in", "of", "to", "for", "is", "it", "on", "at", "by", "an"
    };

    return query
      .Split(new[] { ' ', ',', '.', '?', '!', ';', ':', '-', '_', '/' },
        StringSplitOptions.RemoveEmptyEntries)
      .Where(w => w.Length > 2 && !stopWords.Contains(w))
      .Select(w => w.ToLowerInvariant())
      .Distinct()
      .ToArray();
  }

  private static double CalculateRelevanceScore(string content, string[] keywords)
  {
    if (keywords.Length == 0) return 0;

    var lowerContent = content.ToLowerInvariant();
    var totalScore = 0.0;
    var matchedKeywords = 0;

    foreach (var keyword in keywords)
    {
      var count = CountOccurrences(lowerContent, keyword);
      if (count > 0)
      {
        matchedKeywords++;
        totalScore += Math.Log(1 + count);
      }
    }

    if (matchedKeywords == 0) return 0;

    var coverageBonus = (double)matchedKeywords / keywords.Length;
    return (totalScore * coverageBonus) / Math.Log(1 + content.Length);
  }

  private static int CountOccurrences(string text, string pattern)
  {
    var count = 0;
    var idx = 0;
    while ((idx = text.IndexOf(pattern, idx, StringComparison.Ordinal)) != -1)
    {
      count++;
      idx += pattern.Length;
    }
    return count;
  }

  private static string TruncateContent(string content, int maxLength)
  {
    return content.Length <= maxLength
      ? content
      : content[..maxLength] + "...";
  }

  private IEnumerable<string> SafeGetFiles(string path, string pattern, SearchOption option)
  {
    try
    {
      return Directory.GetFiles(path, pattern, option);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Erro ao listar arquivos em {Path} com padrão {Pattern}", path, pattern);
      return Enumerable.Empty<string>();
    }
  }
}
