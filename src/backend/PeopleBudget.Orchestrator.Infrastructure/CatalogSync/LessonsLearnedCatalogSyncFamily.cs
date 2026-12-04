using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using CatalogFile = PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile.CatalogFile;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>Somente licoes de data/{slug}/out; memorias e indices ficam fora do sincronizador.</summary>
public sealed class LessonsLearnedCatalogSyncFamily(ICatalogFileRepository files, IProjectRepository projects,
  ICatalogFamilyRepository definitions, ICanonicalContentHasher hasher) : ICatalogSyncFamily
{
  private const string BaselineSuffix = ".sync-hash";
  public const string FamilyName = "lessons-learned";
  public string Family => FamilyName;

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope,
    CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    var result = new List<CatalogSyncItem>();
    var stored = (await files.ListByCategoryAsync(FamilyName, scope.AccessibleProjectIds, ct)).ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);
    foreach (var project in (await projects.GetAllAsync(ct)).Where(p => scope.AllowsProject(p.Id.Value) && !string.IsNullOrWhiteSpace(p.Slug)))
    {
      var prefix = $"data/{project.Slug}/out/";
      var directory = ResolveSafePath(repoRoot, prefix.TrimEnd('/'));
      var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      if (directory is not null && Directory.Exists(directory))
        foreach (var file in new[] { "*lessons-learned.md", "licoes-aprendidas.md" }.SelectMany(pattern =>
          Directory.EnumerateFiles(directory, pattern, new EnumerationOptions {
            RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, MatchCasing = MatchCasing.CaseInsensitive })))
        {
          if (!IsLessonFile(file)) continue;
          var relative = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
          if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
          paths.Add(relative);
          stored.TryGetValue(relative, out var document);
          var baselinePath = ResolveSafePath(repoRoot, relative + BaselineSuffix);
          var baseline = File.Exists(baselinePath) ? await File.ReadAllTextAsync(baselinePath!, ct) : null;
          result.Add(Item(relative, await File.ReadAllTextAsync(file, ct), document?.ProjectId == project.Id.Value ? document : null, baseline));
        }
      foreach (var document in stored.Values.Where(f => f.ProjectId == project.Id.Value && IsLessonPath(f.Name)
        && f.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !paths.Contains(f.Name)))
        result.Add(Item(document.Name, null, document));
    }
    return result;
  }

  public async Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.FileHash is null) return false;
    var path = ResolveSafePath(repoRoot, item.SourcePath);
    if (path is null || !await MatchesFileAsync(path, item.FileHash, ct)) return false;
    var owner = await OwnerAsync(item.SourcePath, ct);
    if (owner is null) return false;
    var definition = await definitions.GetByNameAsync(FamilyName, ct);
    if (definition is null) return false;
    var document = await files.GetByNameAsync(item.SourcePath, ct);
    if (document is not null && (document.Category != FamilyName || document.ProjectId != owner)) return false;
    if (!string.Equals(document?.Content, item.DbContent, StringComparison.Ordinal)) return false;
    if (document is not null && item.BaselineHash != item.DbHash) return false;
    var created = document is null;
    document ??= CatalogFile.Create(item.SourcePath, FamilyName, item.FileContent, actor, owner);
    if (!created) document.ApplySyncedContent(item.FileContent, actor);
    document.AssignFamily(definition.Id.Value);
    document.SetProvenance(new(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File));
    if (created) await files.AddAsync(document, ct);
    else if (!await files.TryUpdateContentAsync(document, item.DbContent!, ct)) return false;
    return await RecordBaselineAsync(item, repoRoot, item.FileHash, ct);
  }

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null || item.DbHash is null || !IsLessonPath(item.SourcePath)) return false;
    var path = ResolveSafePath(repoRoot, item.SourcePath);
    var baselinePath = ResolveSafePath(repoRoot, item.SourcePath + BaselineSuffix);
    if (path is null || baselinePath is null) return false;
    if (item.FileHash is not null && item.FileHash != item.BaselineHash) return false;
    if (!await MatchesFileAsync(path, item.FileHash, ct)) return false;
    await WriteAtomicallyAsync(path, item.DbContent, overwrite: item.FileHash is not null, ct);
    return await RecordBaselineAsync(item, repoRoot, item.DbHash, ct);
  }

  public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
    => item.FileHash is { } hash && hash == item.DbHash && hash != item.BaselineHash
      ? RecordBaselineAsync(item, repoRoot, hash, ct)
      : Task.FromResult(false);

  public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
    => Task.FromResult(false);

  private static async Task<bool> RecordBaselineAsync(CatalogSyncItem item, string repoRoot, string hash, CancellationToken ct)
  {
    if (!IsLessonPath(item.SourcePath)) return false;
    var path = ResolveSafePath(repoRoot, item.SourcePath + BaselineSuffix);
    if (path is null) return false;
    await WriteAtomicallyAsync(path, hash, overwrite: true, ct);
    return true;
  }

  private async Task<bool> MatchesFileAsync(string path, string? hash, CancellationToken ct)
    => File.Exists(path) ? hasher.ComputeHash(await File.ReadAllTextAsync(path, ct)) == hash : hash is null;

  private static async Task WriteAtomicallyAsync(string path, string contents, bool overwrite, CancellationToken ct)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try
    {
      await File.WriteAllTextAsync(temporary, contents, ct);
      File.Move(temporary, path, overwrite);
    }
    finally
    {
      File.Delete(temporary);
    }
  }

  public static bool IsLessonFile(string path)
  {
    var name = Path.GetFileName(path);
    return name.Equals("lessons-learned.md", StringComparison.OrdinalIgnoreCase)
      || name.EndsWith("-lessons-learned.md", StringComparison.OrdinalIgnoreCase)
      || name.Equals("licoes-aprendidas.md", StringComparison.OrdinalIgnoreCase);
  }

  private async Task<Guid?> OwnerAsync(string path, CancellationToken ct)
  {
    if (!IsLessonPath(path)) return null;
    var parts = path.Split('/');
    return (await projects.GetAllAsync(ct)).FirstOrDefault(p => p.Slug == parts[1])?.Id.Value;
  }

  private static bool IsLessonPath(string path)
  {
    var parts = path.Split('/');
    return parts.Length >= 4 && parts[0] == "data" && parts[2] == "out"
      && parts.All(IsPathSegment) && IsLessonFile(path);
  }

  private static bool IsPathSegment(string part)
    => part.Length > 0 && !part.EndsWith('.') && !part.EndsWith(' ')
      && !part.Contains('\\') && !part.Contains(':') && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

  private static string? ResolveSafePath(string root, string relative)
  {
    var path = root;
    foreach (var part in relative.Split('/'))
    {
      if (!IsPathSegment(part)) return null;
      path = Path.Combine(path, part);
      try
      {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return null;
      }
      catch (FileNotFoundException) { }
      catch (DirectoryNotFoundException) { }
    }
    return path;
  }

  private static CatalogSyncItem Item(string path, string? content, CatalogFile? document, string? baseline = null)
    => new() { Family = FamilyName, Key = path, SourcePath = path, FileContent = content,
      DbContent = document?.Content, BaselineHash = baseline };
}
