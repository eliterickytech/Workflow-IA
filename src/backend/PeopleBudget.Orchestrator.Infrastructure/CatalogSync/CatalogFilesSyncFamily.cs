using System.Text;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using CatalogFileAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile.CatalogFile;

using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "catalog-files" (RIC-191): cobre os arquivos de texto da base .ai/ que
/// NAO possuem aggregate dedicado — agents, guardrails, instructions, mcp, tools
/// (compartilhados em .ai/_shared/** e especificos em .ai/&lt;slug&gt;/**), os hooks de
/// .ai/hooks/** e o conteudo de stack fora do par instructions/diagram gerenciado
/// pelas familias de subprojeto (ex.: business-rules). Lado DB = CatalogFile.Content
/// (arquivo inteiro) na colecao catalog_files, com ProjectId estruturado: null =
/// compartilhado, Guid = projeto resolvido pelo slug da area. Binarios ficam fora
/// (allowlist de extensoes de texto). A direcao da verdade vem de catalog_families
/// (seed: DbToFile — desde a virada RIC-191 o banco e a verdade e o arquivo e
/// projecao gitignorada, regenerada no boot/Apply; a INGESTAO de arquivo novo ou
/// editado a mao acontece pelo modo Seed, que ignora a direcao).
///
/// <para>Item do banco sem arquivo correspondente vira Export, INDEPENDENTE de ter
/// <c>Provenance</c>. Esse campo so e preenchido em import, entao exigi-lo na varredura
/// tornava invisivel todo item nascido no Portal: cadastrava, gravava no banco, e o DbToFile
/// nunca materializava o arquivo — o consumidor (hook, agente) le o disco e nunca via.
/// Numa familia cuja verdade e o banco, "existe no banco e nao existe em disco" e exatamente
/// a definicao de Export.</para>
/// </summary>
public sealed class CatalogFilesSyncFamily : ICatalogSyncFamily
{
  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
  private static readonly string[] SharedCategories = { "agents", "guardrails", "instructions", "mcp", "tools" };
  private static readonly string[] ProjectCategories = { "agents", "guardrails", "instructions", "instructions-agents", "mcp", "tools", "hooks" };
  private static readonly string[] TextExtensions = { ".md", ".mmd", ".json", ".js", ".cjs", ".mjs", ".ts", ".py", ".yml", ".yaml", ".txt", ".ps1", ".psm1", ".sh" };

  private readonly ICatalogFileRepository _files;
  private readonly IProjectRepository _projects;
  private readonly ICatalogFamilyRepository _familyDefinitions;
  private readonly ILogger<CatalogFilesSyncFamily> _logger;
  private IReadOnlyDictionary<string, Guid>? _projectIdBySlug;
  private Guid? _familyId;

  public CatalogFilesSyncFamily(
    ICatalogFileRepository files,
    IProjectRepository projects,
    ICatalogFamilyRepository familyDefinitions,
    ILogger<CatalogFilesSyncFamily> logger)
  {
    _files = files;
    _projects = projects;
    _familyDefinitions = familyDefinitions;
    _logger = logger;
  }

  public string Family => "catalog-files";

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    var elapsed = Stopwatch.StartNew();
    var items = new List<CatalogSyncItem>();
    if (scope.ReportProgress is { } reportCatalog)
      await reportCatalog("Consultando arquivos de catalogo no banco");
    var dbByName = (await _files.ListForSyncAsync(scope.AccessibleProjectIds, ct))
      .Where(f => !IsRetiredProjectConfig(f.Name))
      .ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);
    _logger.LogInformation("CatalogFiles: leitura de {Count} registros do banco em {ElapsedMs} ms.", dbByName.Count, elapsed.ElapsedMilliseconds);
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    var aiRoot = Path.Combine(repoRoot, ".ai");
    if (Directory.Exists(aiRoot))
    {
      if (scope.ReportProgress is { } reportProjects)
        await reportProjects("Consultando projetos do catalogo");
      var projects = await _projects.GetAllAsync(ct);
      _projectIdBySlug = BuildProjectLookup(projects);
      _logger.LogInformation("CatalogFiles: projetos carregados apos {ElapsedMs} ms.", elapsed.ElapsedMilliseconds);
      var projectSlugs = projects
        .Where(p => !string.IsNullOrWhiteSpace(p.Slug) && scope.AllowsProject(p.Id.Value))
        .Select(p => p.Slug)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
      var knownSlugs = projects
        .Where(p => !string.IsNullOrWhiteSpace(p.Slug))
        .Select(p => p.Slug)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
      var managedStackKeys = projects
        .SelectMany(p => p.SubProjects)
        .Select(s => s.StackKey)
        .Where(k => !string.IsNullOrWhiteSpace(k))
        .Select(k => k!)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

      foreach (var category in SharedCategories)
        await AddDirectoryAsync(items, dbByName, seen, aiRoot, Path.Combine(aiRoot, "_shared", category), skip: null, ct, scope.ReportProgress);

      await AddDirectoryAsync(items, dbByName, seen, aiRoot, Path.Combine(aiRoot, "hooks"),
        skip: rel => rel.StartsWith("hooks/bin/", StringComparison.OrdinalIgnoreCase), ct: ct, onProgress: scope.ReportProgress);

      foreach (var areaDir in Directory.GetDirectories(aiRoot))
      {
        var area = Path.GetFileName(areaDir);
        if (string.Equals(area, "_shared", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(area, "hooks", StringComparison.OrdinalIgnoreCase))
          continue;

        if (!projectSlugs.Contains(area))
        {
          if (knownSlugs.Contains(area))
            _logger.LogInformation("CatalogSync: area .ai/{Area} fora do acesso do usuario; ignorada.", area);
          else
            _logger.LogWarning("CatalogSync: area .ai/{Area} sem projeto de slug correspondente; ignorada.", area);
          continue;
        }

        foreach (var file in Directory.EnumerateFiles(areaDir, "*", SearchOption.TopDirectoryOnly))
        {
          if (IsBootstrapOwned(file) || IsRetiredProjectConfig($"{area}/{Path.GetFileName(file)}"))
            continue;
          await AddFileAsync(items, dbByName, seen, aiRoot, file, ct, scope.ReportProgress);
        }

        foreach (var category in ProjectCategories)
          await AddDirectoryAsync(items, dbByName, seen, aiRoot, Path.Combine(areaDir, category), skip: null, ct, scope.ReportProgress);

        await AddDirectoryAsync(items, dbByName, seen, aiRoot, Path.Combine(areaDir, "stack"),
          skip: rel => IsSubProjectManaged(rel, managedStackKeys), ct: ct, onProgress: scope.ReportProgress);
      }
    }

    foreach (var db in dbByName.Values)
    {
      if (seen.Contains(db.Name))
        continue;
      if (db.ProjectId is Guid owner && !scope.AllowsProject(owner))
        continue;

      items.Add(new CatalogSyncItem
      {
        Family = Family,
        Key = db.Name,
        SourcePath = db.Provenance?.SourcePath ?? $".ai/{db.Name}",
        FileContent = null,
        DbContent = db.Content,
        BaselineHash = db.Provenance?.ContentHash
      });
    }

    _logger.LogInformation("CatalogFiles: verificacao de {Count} itens concluida em {ElapsedMs} ms.", items.Count, elapsed.ElapsedMilliseconds);
    return items;
  }

  private static bool IsSubProjectManaged(string relativeKey, IReadOnlySet<string> managedStackKeys)
  {
    var segments = relativeKey.Split('/');
    if (segments.Length != 5
        || !string.Equals(segments[1], "stack", StringComparison.OrdinalIgnoreCase)
        || !managedStackKeys.Contains(segments[2]))
      return false;

    if (string.Equals(segments[3], "instructions", StringComparison.OrdinalIgnoreCase))
      return relativeKey.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
    if (string.Equals(segments[3], "diagram", StringComparison.OrdinalIgnoreCase))
      return relativeKey.EndsWith(".mmd", StringComparison.OrdinalIgnoreCase);
    return false;
  }

  /// <summary>
  /// <c>.ai/&lt;slug&gt;/PROJECT.md</c> e da familia <c>bootstrap</c>, que o renderiza do catalogo.
  /// Varrido aqui, viraria arquivo sem registro em <c>catalog_files</c>: o modo Seed o importaria
  /// para a colecao errada e uma limpeza de orfaos o apagaria.
  /// </summary>
  /// <param name="file">Arquivo do primeiro nivel da area do projeto.</param>
  private static bool IsBootstrapOwned(string file)
    => string.Equals(Path.GetFileName(file), BootstrapDocument.ProjectFileName, StringComparison.Ordinal);

  private static bool IsRetiredProjectConfig(string key)
  {
    var parts = key.Split('/');
    return parts.Length == 1 && parts[0].Equals("config.json", StringComparison.OrdinalIgnoreCase)
      || parts.Length == 2 && !parts[0].StartsWith('_') &&
         !parts[0].Equals("hooks", StringComparison.OrdinalIgnoreCase) &&
         parts[1].Equals("config.json", StringComparison.OrdinalIgnoreCase);
  }

  private async Task AddDirectoryAsync(
    List<CatalogSyncItem> items,
    IReadOnlyDictionary<string, CatalogFileAggregate> dbByName,
    HashSet<string> seen,
    string aiRoot,
    string directory,
    Func<string, bool>? skip,
    CancellationToken ct,
    Func<string, Task>? onProgress = null)
  {
    if (!Directory.Exists(directory))
      return;

    foreach (var file in EnumerateOwnedFiles(aiRoot, directory, skip))
    {
      var rel = Path.GetRelativePath(aiRoot, file).Replace('\\', '/');
      if (skip is not null && skip(rel))
        continue;
      await AddFileAsync(items, dbByName, seen, aiRoot, file, ct, onProgress);
    }
  }

  internal static IEnumerable<string> EnumerateOwnedFiles(string aiRoot, string directory, Func<string, bool>? skip)
  {
    var pending = new Stack<string>(); pending.Push(directory);
    while (pending.TryPop(out var current))
    {
      foreach (var file in Directory.EnumerateFiles(current, "*", SearchOption.TopDirectoryOnly))
        if (TextExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)) yield return file;
      foreach (var child in Directory.EnumerateDirectories(current))
      {
        var relative = Path.GetRelativePath(aiRoot, child).Replace('\\', '/') + "/";
        if (skip?.Invoke(relative) != true) pending.Push(child);
      }
    }
  }

  private async Task AddFileAsync(
    List<CatalogSyncItem> items,
    IReadOnlyDictionary<string, CatalogFileAggregate> dbByName,
    HashSet<string> seen,
    string aiRoot,
    string file,
    CancellationToken ct,
    Func<string, Task>? onProgress = null)
  {
    if (!TextExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
      return;

    var rel = Path.GetRelativePath(aiRoot, file).Replace('\\', '/');
    if (!seen.Add(rel))
      return;

    if (onProgress is not null)
      await onProgress("Lendo .ai/" + rel);
    var content = await File.ReadAllTextAsync(file, ct);
    dbByName.TryGetValue(rel, out var db);

    items.Add(new CatalogSyncItem
    {
      Family = Family,
      Key = rel,
      SourcePath = $".ai/{rel}",
      FileContent = content,
      DbContent = db?.Content,
      BaselineHash = db?.Provenance?.ContentHash
    });
  }

  public async Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.FileHash is null || IsRetiredProjectConfig(item.Key))
      return false;

    var content = item.FileContent;

    var category = DeriveCategory(item.Key);
    var projectId = await ResolveProjectIdAsync(item.Key, ct);
    var provenance = new CatalogProvenance(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File);
    var existing = await _files.GetByNameAsync(item.Key, ct);

    var familyId = await ResolveFamilyIdAsync(ct);

    if (existing is null)
    {
      var created = CatalogFileAggregate.Create(item.Key, category, content, actor, projectId);
      created.AssignFamily(familyId);
      created.SetProvenance(provenance);
      await _files.AddAsync(created, ct);
      return true;
    }

    existing.ApplySyncedContent(content, actor);
    existing.AssignProject(projectId);
    existing.AssignFamily(familyId);
    existing.SetProvenance(provenance);
    await _files.UpdateAsync(existing, ct);
    return true;
  }

  /// <summary>Resolve (com cache) o _id da definicao desta familia em
  /// catalog_families — FK gravada em catalog_files.familyId (RIC-199).</summary>
  private async Task<Guid?> ResolveFamilyIdAsync(CancellationToken ct)
  {
    _familyId ??= (await _familyDefinitions.GetByNameAsync(Family, ct))?.Id.Value;
    return _familyId;
  }

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null || item.DbHash is null || IsRetiredProjectConfig(item.Key))
      return false;

    var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    await File.WriteAllTextAsync(abs, item.DbContent, Utf8NoBom, ct);

    var existing = await _files.GetByNameAsync(item.Key, ct);
    if (existing is null)
      return true;

    if (existing.FamilyId is null)
      existing.AssignFamily(await ResolveFamilyIdAsync(ct));
    existing.SetProvenance(new CatalogProvenance(item.SourcePath, item.DbHash, DateTime.UtcNow, ECatalogOrigin.Portal));
    await _files.UpdateAsync(existing, ct);
    return true;
  }

  public async Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
  {
    var hash = item.FileHash ?? item.DbHash;
    if (hash is null || string.Equals(hash, item.BaselineHash, StringComparison.Ordinal))
      return false;

    var existing = await _files.GetByNameAsync(item.Key, ct);
    if (existing is null)
      return false;

    existing.SetProvenance(new CatalogProvenance(item.SourcePath, hash, DateTime.UtcNow, ECatalogOrigin.File));
    await _files.UpdateAsync(existing, ct);
    return true;
  }

  public async Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
  {
    if (item.DbContent is not null && item.FileContent is null)
    {
      var existing = await _files.GetByNameAsync(item.Key, ct);
      if (existing is null)
        return false;
      await _files.DeleteAsync(existing.Id, ct);
      return true;
    }

    if (item.FileContent is not null && item.DbContent is null)
    {
      var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
      if (File.Exists(abs))
        File.Delete(abs);
      return true;
    }

    return false;
  }

  /// <summary>Categoria = pasta de origem dentro da area; arquivos na raiz de uma
  /// area de projeto (config.json, INDEX.md) caem em "config".</summary>
  internal static string DeriveCategory(string key)
  {
    var segments = key.Split('/');
    if (string.Equals(segments[0], "hooks", StringComparison.OrdinalIgnoreCase))
      return "hooks";
    return segments.Length > 2 ? segments[1].ToLowerInvariant() : "config";
  }

  private async Task<Guid?> ResolveProjectIdAsync(string key, CancellationToken ct)
  {
    var area = key.Split('/')[0];
    if (string.Equals(area, "_shared", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(area, "hooks", StringComparison.OrdinalIgnoreCase))
      return null;

    if (_projectIdBySlug is null)
    {
      var projects = await _projects.GetAllAsync(ct);
      _projectIdBySlug = BuildProjectLookup(projects);
    }

    return _projectIdBySlug.TryGetValue(area, out var id) ? id : null;
  }

  private static IReadOnlyDictionary<string, Guid> BuildProjectLookup(IEnumerable<Domain.Aggregates.Project.Project> projects)
    => projects.Where(p => !string.IsNullOrWhiteSpace(p.Slug))
      .GroupBy(p => p.Slug, StringComparer.OrdinalIgnoreCase)
      .ToDictionary(g => g.Key, g => g.First().Id.Value, StringComparer.OrdinalIgnoreCase);
}
