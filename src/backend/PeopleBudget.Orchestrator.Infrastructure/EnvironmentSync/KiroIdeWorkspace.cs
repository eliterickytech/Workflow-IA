using System.Text.Json;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

internal static class KiroIdeWorkspace
{
  public static string WorkspaceFile(string home, string slug)
  {
    if (string.IsNullOrWhiteSpace(slug) || slug.Any(value => !char.IsAsciiLetterOrDigit(value) && value is not '-' and not '_'))
      throw new InvalidDataException("Slug invalido para o workspace do Kiro.");
    return Path.Combine(InstalledHarnessProfile.DirectoryFor(home), "kiro-workspaces", slug, "workflow-ai.code-workspace");
  }

  public static IEnumerable<(string Path, string Content)> Build(string home, InstalledHarnessProfile profile,
    string dll, UserHarnessCatalog catalog, IReadOnlyList<(string Name, string Path)>? subprojects)
  {
    var workspace = WorkspaceFile(home, profile.ProjectSlug);
    var directory = Path.GetDirectoryName(workspace)!;
    const string managedRoot = "harness-root";
    var managedDirectory = Path.Combine(directory, managedRoot);
    foreach (var (path, eventName) in KiroHookConfigRenderer.Targets)
      yield return (Path.Combine(managedDirectory, path),
        KiroHookConfigRenderer.Render(catalog, eventName,
          UserHarnessInstaller.Command(dll, "kiro", "kiro-event " + eventName + " ide-workspace")));

    var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    var folders = new List<(string Name, string Path)> { ("Workflow AI", Path.GetFullPath(profile.Repository)) };
    var seen = new HashSet<string>(comparer) { folders[0].Path, managedDirectory };
    foreach (var (name, path) in subprojects ?? [])
    {
      if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path)) continue;
      var absolute = Path.GetFullPath(path);
      if (seen.Add(absolute)) folders.Add((name, absolute));
    }
    folders.Add(("Workflow AI - Hooks do Kiro", managedRoot));
    var content = JsonSerializer.Serialize(new { folders = folders.Select(folder => new { name = folder.Name, path = folder.Path }) },
      new JsonSerializerOptions { WriteIndented = true }) + "\n";
    yield return (workspace, content);
  }

  public static async Task RemoveWorkspaceCopiesAsync(string repository, UserHarnessBackup backup, CancellationToken ct)
  {
    var kiro = Path.Combine(repository, ".kiro");
    var directory = Path.Combine(kiro, "hooks");
    if (!Directory.Exists(directory)
        || File.GetAttributes(kiro).HasFlag(FileAttributes.ReparsePoint)
        || File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)) return;

    var managed = Directory.EnumerateFiles(directory, "*.json")
      .Where(path => !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint) && KiroHookConfigRenderer.IsManaged(path))
      .ToList();
    if (managed.Count == 0) return;

    await backup.CaptureDirectoryAsync(directory, ct);
    foreach (var path in managed)
    {
      ct.ThrowIfCancellationRequested();
      if (File.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)
          && KiroHookConfigRenderer.IsManaged(path))
        File.Delete(path);
    }
    if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
    if (!Directory.EnumerateFileSystemEntries(kiro).Any()) Directory.Delete(kiro);
  }
}
