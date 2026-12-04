namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

internal sealed class UserHarnessBackup(string installation)
{
  private readonly HashSet<string> _captured = new(OperatingSystem.IsWindows()
    ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
  private readonly List<string> _directories = [];
  private string? _root;

  public IReadOnlyList<string> Paths => _root is null ? [] : [_root];

  public Task CaptureFileAsync(string path, CancellationToken ct, bool includeLinkedContent = false)
    => !includeLinkedContent && _directories.Any(directory => Contains(directory, path))
      ? Task.CompletedTask : CaptureAsync(path, false, ct);

  public Task CaptureDirectoryAsync(string path, CancellationToken ct)
    => _directories.Any(directory => Contains(directory, path))
      ? Task.CompletedTask : CaptureAsync(path, true, ct);

  private async Task CaptureAsync(string path, bool directory, CancellationToken ct)
  {
    path = Path.GetFullPath(path);
    if (_captured.Contains(path)) return;
    _root ??= Path.Combine(installation, "backups", $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
    DirectoryInfo? sourceDirectory = null;
    if (directory)
    {
      var source = new DirectoryInfo(path);
      sourceDirectory = source.ResolveLinkTarget(returnFinalTarget: true) as DirectoryInfo ?? source;
      if (Contains(path, _root) || Contains(sourceDirectory.FullName, _root))
        throw new IOException($"A pasta de backup esta dentro da pasta de origem: {path}.");
    }
    if (OperatingSystem.IsWindows()) Directory.CreateDirectory(_root);
    else Directory.CreateDirectory(_root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    var entry = Path.Combine(_root, $"{_captured.Count + 1:D3}-{Path.GetFileName(path)}");
    Directory.CreateDirectory(entry);
    var destination = Path.Combine(entry, "original", Path.GetFileName(path));
    if (sourceDirectory is not null)
      CopyDirectory(sourceDirectory, destination, ct);
    else
    {
      Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
      await using var source = File.OpenRead(path);
      await using var copy = File.Create(destination);
      await source.CopyToAsync(copy, ct);
    }
    await File.WriteAllTextAsync(Path.Combine(entry, "origin.txt"), path, ct);
    _captured.Add(path);
    if (directory) _directories.Add(path);
  }

  private static bool Contains(string directory, string file)
  {
    var relative = Path.GetRelativePath(directory, file);
    return !Path.IsPathRooted(relative) && relative != ".."
      && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
  }

  private static void CopyDirectory(DirectoryInfo source, string destination, CancellationToken ct)
  {
    if (source.LinkTarget is { } target)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
      Directory.CreateSymbolicLink(destination, target);
      return;
    }
    Directory.CreateDirectory(destination);
    foreach (var file in source.EnumerateFiles())
    {
      ct.ThrowIfCancellationRequested();
      var path = Path.Combine(destination, file.Name);
      if (file.LinkTarget is { } link) File.CreateSymbolicLink(path, link);
      else file.CopyTo(path);
    }
    foreach (var child in source.EnumerateDirectories())
    {
      ct.ThrowIfCancellationRequested();
      CopyDirectory(child, Path.Combine(destination, child.Name), ct);
    }
  }
}
