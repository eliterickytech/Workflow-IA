using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

/// <summary>
/// Consulta o conteudo atual do repositorio com BM25 e reforco por caminho.
/// Devolve os caminhos para leitura pela CLI, sem copiar arquivos inteiros para o prompt.
/// Arquivos de configuracao contribuem apenas com o nome, preservando seus valores.
/// </summary>
public class RepositoryContextProvider : IRepositoryContextProvider
{
  private static readonly string[] AllowedExtensions =
  [
    ".cs", ".csproj", ".sln", ".json", ".md", ".yml", ".yaml",
    ".xml", ".props", ".targets", ".ts", ".tsx", ".js", ".jsx",
    ".py", ".sql", ".html", ".css", ".scss", ".sass", ".less", ".vue", ".razor"
  ];

  private readonly ExecutionAutomationSettings _settings;
  private readonly ILogger<RepositoryContextProvider> _logger;

  public RepositoryContextProvider(
    IOptions<ExecutionAutomationSettings> settings,
    ILogger<RepositoryContextProvider> logger)
  {
    _settings = settings.Value;
    _logger = logger;
  }

  public async Task<string> BuildContextAsync(
    ExecutionWorkspaceInfo workspace,
    string activity,
    IReadOnlyCollection<string> projects,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(workspace.RepositoryPath))
      return string.Empty;
    if (!Directory.Exists(workspace.RepositoryPath))
      throw new DirectoryNotFoundException("Repositorio configurado indisponivel para consulta ao codigo atual.");

    var keywords = ExtractKeywords(activity, projects);
    if (keywords.Count == 0)
      return string.Empty;

    var corpus = new List<(string Path, Dictionary<string, int> Terms, int Length)>();
    foreach (var path in EnumerateSourceFiles(workspace.RepositoryPath))
    {
      ct.ThrowIfCancellationRequested();
      var text = Path.GetRelativePath(workspace.RepositoryPath, path);
      if (Path.GetExtension(path) is not (".json" or ".xml" or ".yml" or ".yaml"))
      {
        try
        {
          if (new FileInfo(path).Length <= 1_000_000)
            text += "\n" + await File.ReadAllTextAsync(path, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
          _logger.LogWarning(ex, "Arquivo fonte nao pode ser consultado: {Path}", path);
        }
      }
      var terms = Tokenize(text).GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
      corpus.Add((path, terms, terms.Values.Sum()));
    }
    var averageLength = Math.Max(1, corpus.Count == 0 ? 1 : corpus.Average(d => d.Length));
    var frequencies = keywords.ToDictionary(k => k, k => corpus.Count(d => d.Terms.ContainsKey(k)), StringComparer.OrdinalIgnoreCase);
    var candidates = corpus
      .Select(document => new { document.Path, Score = ScoreFile(document.Path, keywords) + keywords.Sum(keyword =>
      {
        var frequency = document.Terms.GetValueOrDefault(keyword);
        if (frequency == 0) return 0;
        var idf = Math.Log(1 + (corpus.Count - frequencies[keyword] + 0.5) / (frequencies[keyword] + 0.5));
        return idf * frequency * 2.2 / (frequency + 1.2 * (0.25 + 0.75 * document.Length / averageLength));
      }) })
      .Where(item => item.Score > 0)
      .OrderByDescending(item => item.Score)
      .ThenBy(item => item.Path.Length)
      .Take(Math.Max(1, _settings.MaxRepositoryContextFiles))
      .ToList();

    if (candidates.Count == 0)
      return string.Empty;

    var builder = new StringBuilder();

    foreach (var candidate in candidates)
    {
      ct.ThrowIfCancellationRequested();

      try
      {
        var relativePath = Path.GetRelativePath(workspace.RepositoryPath, candidate.Path).Replace('\\', '/');
        builder.AppendLine($"- {relativePath}");
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        _logger.LogDebug(ex, "Skipping repository index entry {Path}", candidate.Path);
      }
    }

    _logger.LogInformation("Codigo consultado antes da geracao. Mode=local-bm25 Files={Files} Matches={Matches}", corpus.Count, candidates.Count);
    return builder.ToString().Trim();
  }

  private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    { ".git", "bin", "obj", "node_modules", ".ai", ".agents", ".claude", "coverage", "dist", ".angular" };

  private static IEnumerable<string> EnumerateSourceFiles(string root)
  {
    foreach (var entry in Directory.EnumerateFileSystemEntries(root))
    {
      var attributes = File.GetAttributes(entry);
      if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
      if ((attributes & FileAttributes.Directory) != 0)
      {
        if (!IgnoredDirectories.Contains(Path.GetFileName(entry)))
          foreach (var file in EnumerateSourceFiles(entry)) yield return file;
      }
      else if (IsEligibleFile(entry)) yield return entry;
    }
  }

  private static IEnumerable<string> Tokenize(string text)
    => Regex.Matches(Regex.Replace(text, "([a-z0-9])([A-Z])", "$1 $2"), @"[\p{L}\p{Nd}]{3,}")
      .Select(match => match.Value.ToLowerInvariant());

  private static HashSet<string> ExtractKeywords(string activity, IReadOnlyCollection<string> projects)
  {
    var tokens = Tokenize($"{activity} {string.Join(' ', projects)}");

    return tokens.ToHashSet(StringComparer.OrdinalIgnoreCase);
  }

  private static bool IsEligibleFile(string path)
  {
    var extension = Path.GetExtension(path);
    if (!AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
      return false;

    var normalized = path.Replace('\\', '/');
    return !normalized.Contains("/.git/", StringComparison.OrdinalIgnoreCase) &&
           !normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase) &&
           !normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase) &&
           !normalized.Contains("/node_modules/", StringComparison.OrdinalIgnoreCase);
  }

  private static int ScoreFile(string path, HashSet<string> keywords)
  {
    var fileName = Path.GetFileNameWithoutExtension(path);
    var normalizedPath = path.Replace('\\', '/').ToLowerInvariant();
    var score = 0;

    foreach (var keyword in keywords)
    {
      if (fileName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
        score += 5;

      if (normalizedPath.Contains(keyword, StringComparison.OrdinalIgnoreCase))
        score += 2;
    }

    if (score > 0)
      return score;

    return keywords.Any(keyword => normalizedPath.Contains(keyword, StringComparison.OrdinalIgnoreCase))
      ? 1
      : 0;
  }
}
