using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Files;

/// <summary>
/// Acesso ao workspace, aos caminhos do Portal e a memoria do harness.
/// </summary>
public sealed partial class WorkspaceAdapter(IOrchestratorApi? api = null) : IWorkspace
{
  private readonly Lazy<string> _root = new(HookEnvironment.ProjectRoot);

  public string ProjectRoot => _root.Value;

  public string Slug => HookEnvironment.ProjectSlug();

  public string? ReadFile(string absolutePath)
  {
    try { return File.Exists(absolutePath) ? File.ReadAllText(absolutePath) : null; }
    catch (Exception) { return null; }
  }

  public bool FileExists(string absolutePath)
  {
    try { return File.Exists(absolutePath); }
    catch (Exception) { return false; }
  }

  public long FileSize(string absolutePath)
  {
    try { return File.Exists(absolutePath) ? new FileInfo(absolutePath).Length : 0; }
    catch (Exception) { return 0; }
  }

  public bool DirectoryExists(string absolutePath)
  {
    try { return Directory.Exists(absolutePath); }
    catch (Exception) { return false; }
  }

  public IReadOnlyList<string> ListFiles(string absoluteDir, string pattern)
  {
    try
    {
      return Directory.Exists(absoluteDir)
        ? Directory.GetFiles(absoluteDir, pattern, SearchOption.AllDirectories)
        : [];
    }
    catch (Exception) { return []; }
  }

  public string? FindMemoryDir()
  {
    var local = Path.Combine(ProjectRoot, "data", "memory");
    if (DirectoryExists(local)) return local;

    try
    {
      var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
      var basePath = Path.Combine(home, ".claude", "projects");
      if (!Directory.Exists(basePath)) return null;

      var cwd = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR") ?? Environment.CurrentDirectory;
      var escaped = NonAlphaNumRegex().Replace(cwd, "-");
      var candidate = Path.Combine(basePath, escaped, "memory");
      if (Directory.Exists(candidate)) return candidate;

      foreach (var p in Directory.EnumerateDirectories(basePath))
      {
        if (p.Contains("hr-workflow-ai", StringComparison.OrdinalIgnoreCase)
            && Directory.Exists(Path.Combine(p, "memory")))
          return Path.Combine(p, "memory");
      }
      return null;
    }
    catch (Exception)
    {
      return null;
    }
  }

  public IReadOnlyDictionary<string, string>? ProjectRepositories()
  {
    var context = api?.GetSessionContext().Context;
    if (context?.ActiveProject is not { } project
        || !string.Equals(project.Slug, Slug, StringComparison.OrdinalIgnoreCase))
      return null;

    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var subProject in context.SubProjects)
    {
      var path = subProject.Path;
      try
      {
        result[subProject.Name] = string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFullPath(path, ProjectRoot);
      }
      catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
      {
        result[subProject.Name] = string.Empty;
      }
    }
    return result;
  }

  public DateTime? LastWriteUtc(string absolutePath)
  {
    try { return File.Exists(absolutePath) ? File.GetLastWriteTimeUtc(absolutePath) : null; }
    catch (Exception) { return null; }
  }

  public bool WriteFile(string absolutePath, string content)
  {
    try
    {
      Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);
      File.WriteAllText(absolutePath, content);
      return true;
    }
    catch (Exception) { return false; }
  }

  [GeneratedRegex("[^A-Za-z0-9]")]
  private static partial Regex NonAlphaNumRegex();
}
