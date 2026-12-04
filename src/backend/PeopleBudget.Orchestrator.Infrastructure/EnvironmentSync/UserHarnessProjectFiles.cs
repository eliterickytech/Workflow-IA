using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

internal sealed class UserHarnessProjectFiles(string installation)
{
  private static readonly StringComparer PathComparer = OperatingSystem.IsWindows()
    ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

  public async Task InstallAsync(string slug, IReadOnlyDictionary<string, string> projectFiles,
    IReadOnlyList<(string Source, string Target)> skillTargets, string claudeDirectory, string copilotDirectory,
    UserHarnessBackup backup, CancellationToken ct, Func<string, Task> reportFile)
  {
    var snapshot = Inside(Path.Combine(installation, "projects"), slug);
    var ownershipPath = Path.Combine(installation, "project-files.json");
    var owned = File.Exists(ownershipPath)
      ? JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(ownershipPath, ct)) ?? new()
      : new();
    var previous = new Dictionary<string, string>(owned, PathComparer);
    var installed = new Dictionary<string, string>(PathComparer);
    var nativeFiles = new List<(string Destination, byte[] Content, string? SkillFolder)>();
    var expectedSnapshot = new HashSet<string>(PathComparer);

    foreach (var (relative, text) in projectFiles)
    {
      var destination = Inside(snapshot, relative);
      var content = Encoding.UTF8.GetBytes(text);
      expectedSnapshot.Add(destination);
      await WriteAsync(destination, content, ct);

      foreach (var (prefix, target) in skillTargets)
      {
        var skillPath = prefix + "/";
        if (relative.StartsWith(skillPath, StringComparison.Ordinal))
        {
          var skillFile = relative[skillPath.Length..];
          var firstSlash = skillFile.IndexOf('/');
          var folder = firstSlash < 0 ? target : Inside(target, skillFile[..firstSlash]);
          nativeFiles.Add((Inside(target, skillFile), content, folder));
        }
      }

      if (relative == ".claude/launch.json")
        nativeFiles.Add((Path.Combine(claudeDirectory, "launch.json"), content, null));
      if (relative == ".github/copilot-instructions.md")
        await InstallCopilotInstructionsAsync(Path.Combine(copilotDirectory, "copilot-instructions.md"), text, backup, ct);
      await reportFile(relative);
    }

    if (Directory.Exists(snapshot))
      foreach (var file in Directory.EnumerateFiles(snapshot, "*", new EnumerationOptions
      {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint
      }))
        if (!expectedSnapshot.Contains(file)) File.Delete(file);

    var updates = new List<(string Destination, byte[] Content, string Digest)>();
    foreach (var (destination, content, skillFolder) in nativeFiles)
    {
      var digest = Digest(content);
      if (File.Exists(destination))
      {
        var actual = Digest(await File.ReadAllBytesAsync(destination, ct));
        var isOurs = previous.TryGetValue(destination, out var saved) && saved == actual;
        if (!isOurs && actual == digest) continue;
        if (!isOurs)
        {
          var folder = skillFolder ?? Path.GetDirectoryName(destination)!;
          await backup.CaptureDirectoryAsync(folder, ct);
          if (UsesLink(destination, folder))
            await backup.CaptureFileAsync(destination, ct, includeLinkedContent: true);
        }
      }
      updates.Add((destination, content, digest));
    }

    foreach (var (destination, content, digest) in updates)
    {
      await WriteAsync(destination, content, ct);
      installed[destination] = digest;
    }

    foreach (var (file, digest) in previous)
      if (!installed.ContainsKey(file) && IsManagedDestination(file, skillTargets, claudeDirectory)
          && File.Exists(file) && Digest(await File.ReadAllBytesAsync(file, ct)) == digest)
        File.Delete(file);

    await WriteAsync(ownershipPath, JsonSerializer.SerializeToUtf8Bytes(installed), ct);
  }

  private static bool UsesLink(string path, string skillFolder)
  {
    if (new FileInfo(path).LinkTarget is not null) return true;
    for (var folder = new FileInfo(path).Directory;
         folder is not null && !PathComparer.Equals(folder.FullName, skillFolder); folder = folder.Parent)
      if (folder.LinkTarget is not null) return true;
    return false;
  }

  internal static async Task RemoveWorkspaceSkillCopiesAsync(string root,
    IReadOnlyDictionary<string, string> files, UserHarnessBackup backup, CancellationToken ct)
  {
    root = Path.GetFullPath(root);
    if (new DirectoryInfo(root).Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
    foreach (var (relative, content) in files)
    {
      var parts = relative.Split('/');
      if (parts.Length < 4 || parts[0] is not (".claude" or ".github" or ".kiro" or ".agents" or ".gemini")
          || parts[1] != "skills" || parts.Any(part => part is "" or "." or ".."
            || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains('\\')))
        continue;
      var path = Inside(root, relative);
      if (!File.Exists(path) || UsesLink(path, root)
          || !string.Equals(await File.ReadAllTextAsync(path, ct), content, StringComparison.Ordinal))
        continue;

      await backup.CaptureDirectoryAsync(Inside(root, string.Join('/', parts.Take(3))), ct);
      if (!File.Exists(path) || !string.Equals(await File.ReadAllTextAsync(path, ct), content, StringComparison.Ordinal))
        continue;
      File.Delete(path);
      for (var folder = Path.GetDirectoryName(path);
           folder is not null && !PathComparer.Equals(folder, root)
             && !Directory.EnumerateFileSystemEntries(folder).Any();
           folder = Path.GetDirectoryName(folder))
        Directory.Delete(folder);
    }
  }

  private static async Task InstallCopilotInstructionsAsync(string path, string content, UserHarnessBackup backup, CancellationToken ct)
  {
    const string begin = "<!-- BEGIN Workflow AI -->";
    const string end = "<!-- END Workflow AI -->";
    var instructions = $"{begin}\n{content.TrimEnd()}\n{end}";
    var current = File.Exists(path) ? await File.ReadAllTextAsync(path, ct) : "";
    var start = current.IndexOf(begin, StringComparison.Ordinal);
    var finish = current.IndexOf(end, StringComparison.Ordinal);
    if ((start >= 0 || finish >= 0) && finish <= start)
      throw new InvalidDataException($"Bloco de instrucoes do Workflow AI incompleto em {path}.");
    var updated = start < 0
      ? (current.Length == 0 ? "" : current.TrimEnd() + "\n\n") + instructions + "\n"
      : current[..start] + instructions + current[(finish + end.Length)..];
    if (current != updated && File.Exists(path)) await backup.CaptureFileAsync(path, ct);
    await WriteAsync(path, Encoding.UTF8.GetBytes(updated), ct);
  }

  private static bool IsManagedDestination(string file, IReadOnlyList<(string Source, string Target)> targets, string claude)
    => PathComparer.Equals(file, Path.Combine(claude, "launch.json"))
      || targets.Any(target =>
      {
        var relative = Path.GetRelativePath(target.Target, file);
        return IsInside(relative) && relative != ".";
      });

  private static bool IsInside(string relative)
    => !Path.IsPathRooted(relative) && relative != ".."
      && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);

  private static string Inside(string root, string relative)
  {
    var file = Path.GetFullPath(relative, Path.GetFullPath(root));
    if (!IsInside(Path.GetRelativePath(root, file)))
      throw new InvalidDataException($"Arquivo fora da raiz do projeto: {relative}.");
    return file;
  }

  private static string Digest(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

  private static async Task WriteAsync(string path, byte[] content, CancellationToken ct)
  {
    if (File.Exists(path) && (await File.ReadAllBytesAsync(path, ct)).AsSpan().SequenceEqual(content)) return;
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var temp = $"{path}.{Guid.NewGuid():N}.tmp";
    try
    {
      await File.WriteAllBytesAsync(temp, content, ct);
      File.Move(temp, path, overwrite: true);
    }
    finally { File.Delete(temp); }
  }
}
