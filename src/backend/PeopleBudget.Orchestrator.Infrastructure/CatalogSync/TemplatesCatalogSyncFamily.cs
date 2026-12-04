using System.Text;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "templates" (RIC-148): sincroniza os templates NAO-prompt (SDD, PR,
/// lessons, instruction templates) que vivem em <c>.ai/_shared/templates/**</c>
/// (genericos) e <c>.ai/&lt;slug&gt;/templates/**</c> (especificos do projeto). Reusa o
/// aggregate <see cref="PromptTemplate"/> (colecao prompt_templates) — que ja e um
/// store generico de conteudo versionado com proveniencia — em vez de um aggregate
/// novo (DRY). Distingue os templates de arquivo por <see cref="GroupByTag"/>.
/// A direcao da verdade vem de catalog_families (seed: DbToFile — a edicao acontece
/// na tela Modelos de Prompt do Portal; o arquivo em disco e projecao regeneravel
/// consumida em runtime por ma-hooks e pelas CLIs dos agentes).
/// A Key/Name e o caminho relativo a partir do <c>.ai</c>, o que ja codifica o
/// split _shared vs projeto.
///
/// <para>Item do banco sem arquivo correspondente vira Export, INDEPENDENTE de ter
/// <c>Provenance</c>. Esse campo so e preenchido em import, entao exigi-lo na varredura
/// tornava invisivel todo item nascido no Portal: cadastrava, gravava no banco, e o DbToFile
/// nunca materializava o arquivo — o consumidor (hook, agente) le o disco e nunca via.
/// Numa familia cuja verdade e o banco, "existe no banco e nao existe em disco" e exatamente
/// a definicao de Export.</para>
/// </summary>
public sealed class TemplatesCatalogSyncFamily : ICatalogSyncFamily
{
  private const string GroupByTag = "file-template";
  private const string RetiredConfigValidator = "_shared/templates/hooks/config_json_validator/";
  private static readonly string[] TemplateExtensions = { ".md", ".js" };
  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
  private readonly IPromptTemplateRepository _templates;
  private readonly IProjectRepository _projects;
  private IReadOnlyDictionary<string, Guid>? _projectIdBySlug;

  public TemplatesCatalogSyncFamily(IPromptTemplateRepository templates, IProjectRepository projects)
  {
    _templates = templates;
    _projects = projects;
  }

  public string Family => "templates";

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    var items = new List<CatalogSyncItem>();
    var dbByName = (await _templates.ListActiveAsync(ct))
      .Where(t => string.Equals(t.GroupBy, GroupByTag, StringComparison.OrdinalIgnoreCase))
      .ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

    var aiRoot = Path.Combine(repoRoot, ".ai");
    var fileKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    var projects = await _projects.GetAllAsync(ct);
    var blockedSlugs = projects
      .Where(p => !string.IsNullOrWhiteSpace(p.Slug) && !scope.AllowsProject(p.Id.Value))
      .Select(p => p.Slug)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    foreach (var dir in TemplateDirectories(aiRoot))
    {
      var area = Path.GetFileName(Path.GetDirectoryName(dir))!;
      if (blockedSlugs.Contains(area))
        continue;

      foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
      {
        if (!TemplateExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
          continue;

        var rel = Path.GetRelativePath(aiRoot, file).Replace('\\', '/');
        if (IsRetiredTemplate(rel))
          continue;
        fileKeys.Add(rel);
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
    }

    foreach (var db in dbByName.Values)
    {
      if (IsRetiredTemplate(db.Name))
        continue;
      if (fileKeys.Contains(db.Name))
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

    return items;
  }

  private static bool IsRetiredTemplate(string name)
    => name.StartsWith(RetiredConfigValidator, StringComparison.OrdinalIgnoreCase)
      || PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement.TechnicalRefinementFormat.RetiredTemplates.Contains(name, StringComparer.OrdinalIgnoreCase);

  private static IEnumerable<string> TemplateDirectories(string aiRoot)
  {
    if (!Directory.Exists(aiRoot))
      yield break;

    foreach (var area in Directory.GetDirectories(aiRoot))
    {
      var templates = Path.Combine(area, "templates");
      if (Directory.Exists(templates))
        yield return templates;
    }
  }

  public async Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (IsRetiredTemplate(item.Key))
      return false;
    if (item.FileContent is null || item.FileHash is null)
      return false;

    var provenance = new CatalogProvenance(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File);
    var projectId = await ResolveProjectIdAsync(item.Key, ct);
    var existing = await _templates.GetByNameAsync(item.Key, ct);

    if (existing is null)
    {
      var created = PromptTemplate.Create(item.Key, item.FileContent, actor, groupBy: GroupByTag);
      if (projectId is not null)
        created.AssignProject(projectId, actor);
      created.SetProvenance(provenance);
      await _templates.AddAsync(created, ct);
      return true;
    }

    existing.Update(existing.Name, item.FileContent, actor, groupBy: GroupByTag);
    if (existing.ProjectId is null && projectId is not null)
      existing.AssignProject(projectId, actor);
    existing.SetProvenance(provenance);
    await _templates.UpdateAsync(existing, ct);
    return true;
  }

  /// <summary>Escopo estruturado (RIC-191): a area do caminho (Key relativo a .ai)
  /// resolve o projeto pelo Slug — "_shared" = compartilhado (null). Nunca sobrescreve
  /// um ProjectId ja definido no Portal.</summary>
  private async Task<Guid?> ResolveProjectIdAsync(string key, CancellationToken ct)
  {
    var area = key.Split('/')[0];
    if (string.Equals(area, "_shared", StringComparison.OrdinalIgnoreCase))
      return null;

    if (_projectIdBySlug is null)
    {
      var projects = await _projects.GetAllAsync(ct);
      _projectIdBySlug = projects
        .Where(p => !string.IsNullOrWhiteSpace(p.Slug))
        .GroupBy(p => p.Slug, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.First().Id.Value, StringComparer.OrdinalIgnoreCase);
    }

    return _projectIdBySlug.TryGetValue(area, out var id) ? id : null;
  }

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null || item.DbHash is null)
      return false;

    var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    await File.WriteAllTextAsync(abs, item.DbContent, Utf8NoBom, ct);

    var existing = await _templates.GetByNameAsync(item.Key, ct);
    if (existing is null)
      return true;

    existing.SetProvenance(new CatalogProvenance(item.SourcePath, item.DbHash, DateTime.UtcNow, ECatalogOrigin.Portal));
    await _templates.UpdateAsync(existing, ct);
    return true;
  }

  public async Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
  {
    var hash = item.FileHash ?? item.DbHash;
    if (hash is null || string.Equals(hash, item.BaselineHash, StringComparison.Ordinal))
      return false;

    var existing = await _templates.GetByNameAsync(item.Key, ct);
    if (existing is null)
      return false;

    existing.SetProvenance(new CatalogProvenance(item.SourcePath, hash, DateTime.UtcNow, ECatalogOrigin.File));
    await _templates.UpdateAsync(existing, ct);
    return true;
  }

  public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.DbContent is not null)
      return Task.FromResult(false);

    var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    if (File.Exists(abs))
      File.Delete(abs);
    return Task.FromResult(true);
  }
}
