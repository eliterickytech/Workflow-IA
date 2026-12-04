using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Services.Skills;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "skills" (RIC-63, refeita na RIC-281): projeta as skills POR PROJETO em
/// <c>.ai/&lt;slug&gt;/skills/&lt;nome&gt;/</c>. Lado banco = <c>Skill.Content</c> (o SKILL.md) mais os
/// anexos; lado disco = a pasta da skill no projeto.
///
/// <para>Quais skills vao para um projeto decide <see cref="SkillApplicability"/>: as proprias do
/// projeto e as compartilhadas cujo <c>Requires</c> o perfil do projeto satisfaz. Um projeto Jira
/// recebe <c>jira-connector</c>; um projeto Linear recebe <c>linear-connector</c>; nenhum recebe
/// os dois. Uma skill compartilhada aparece em N projetos como N copias do mesmo documento.</para>
///
/// <para>Sem baseline por item (como a <c>mcp-config</c>): o conteudo e derivado do banco, e
/// arquivo diferente do banco e exportado. O Import (arquivo -> banco) continua existindo para
/// quem editar o SKILL.md no disco e rodar FileToDb de proposito; ele atualiza o documento que
/// o projeto enxerga com aquele nome.</para>
///
/// <para>A pasta antiga <c>.ai/_shared/skills/</c> nao e mais lida nem escrita por esta familia; o
/// processo de sincronizacao do ambiente a remove.</para>
/// </summary>
public sealed class SkillsCatalogSyncFamily : ICatalogSyncFamily
{
  public const string FamilyName = "skills";

  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

  private readonly ISkillRepository _skills;
  private readonly IProjectRepository _projects;
  private readonly IProjectCapabilityProfileResolver _capabilities;

  public SkillsCatalogSyncFamily(
    ISkillRepository skills,
    IProjectRepository projects,
    IProjectCapabilityProfileResolver capabilities)
  {
    _skills = skills;
    _projects = projects;
    _capabilities = capabilities;
  }

  public string Family => FamilyName;

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(
    string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    var items = new List<CatalogSyncItem>();
    var allSkills = await _skills.FindAsync(new AllSkillsSpecification(), ct);

    foreach (var project in await ProjectsInScopeAsync(scope, ct))
    {
      var skillScope = new SkillScope(project.Id.Value, project.Slug, await _capabilities.ResolveAsync(project.Id.Value, ct));
      var visible = SkillApplicability.VisibleTo(allSkills, skillScope)
        .Where(s => !string.IsNullOrWhiteSpace(s.Content))
        .ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

      var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var projectFolder = Path.Combine(repoRoot, SkillCatalogPath.ProjectFolder(project.Slug).Replace('/', Path.DirectorySeparatorChar));

      if (Directory.Exists(projectFolder))
      {
        foreach (var dir in Directory.GetDirectories(projectFolder))
        {
          var name = Path.GetFileName(dir);
          var skillMd = Path.Combine(dir, SkillCatalogPath.SkillFileName);
          if (!File.Exists(skillMd))
            continue;

          seen.Add(name);
          visible.TryGetValue(name, out var db);
          var fileContent = await File.ReadAllTextAsync(skillMd, ct);
          items.Add(Item(project.Slug, name, fileContent, db?.Content,
            fileFingerprint: db is null ? null : await FileFingerprintAsync(fileContent, dir, db, ct),
            dbFingerprint: db is null ? null : DbFingerprint(db), skill: db));
        }
      }

      foreach (var db in visible.Values)
        if (!seen.Contains(db.Name))
          items.Add(Item(project.Slug, db.Name, fileContent: null, db.Content, dbFingerprint: DbFingerprint(db), skill: db));
    }

    return items;
  }

  public async Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.FileHash is null)
      return false;

    var skill = await FindVisibleAsync(item.Key, ct);
    if (skill is null)
      return false;

    skill.ApplySyncedContent(item.FileContent);
    skill.SetProvenance(new CatalogProvenance(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File));
    await _skills.UpdateAsync(skill, ct);
    return true;
  }

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null)
      return false;

    var (slug, name) = Split(item.Key);
    await WriteAsync(repoRoot, item.SourcePath, item.DbContent, ct);

    var skill = await FindVisibleAsync(item.Key, ct);
    if (skill is null)
      return true;

    foreach (var attachment in skill.Attachments)
      await WriteAsync(repoRoot, SkillCatalogPath.AttachmentFile(slug, name, attachment.Path), attachment.Content, ct);

    if (item.DbHash is not null && skill.Provenance?.ContentHash != item.DbHash)
    {
      skill.SetProvenance(new CatalogProvenance(
        SkillCatalogPath.SkillFile(slug, name), item.DbHash, DateTime.UtcNow, ECatalogOrigin.Portal));
      await _skills.UpdateAsync(skill, ct);
    }

    return true;
  }

  public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  /// <summary>
  /// A pasta de skills e so projecao: skill nao se cria em disco, e o import so atualiza skill que
  /// o banco ja tem. Pasta sem skill no banco e, portanto, sempre resto de skill apagada, e sai no
  /// proprio Apply, sem esperar um Prune que exige perfil de Administrador.
  /// </summary>
  public bool RemovesOrphansOnApply => true;

  /// <summary>Pasta da skill que o projeto NAO enxerga mais (tracker trocado, skill desativada ou
  /// removida): apaga a pasta inteira, anexos inclusive. Roda no Apply e no Prune.</summary>
  public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.DbContent is not null)
      return Task.FromResult(false);

    var (slug, name) = Split(item.Key);
    var folder = Path.Combine(repoRoot, SkillCatalogPath.Folder(slug, name).Replace('/', Path.DirectorySeparatorChar));
    if (Directory.Exists(folder))
      Directory.Delete(folder, recursive: true);
    return Task.FromResult(true);
  }

  /// <summary>Projetos ativos que o escopo alcanca. Escopo de sistema enxerga todos.</summary>
  private async Task<IReadOnlyList<Project>> ProjectsInScopeAsync(CatalogSyncScope scope, CancellationToken ct)
    => (await _projects.GetAllAsync(ct))
      .Where(p => p.IsActive && !string.IsNullOrWhiteSpace(p.Slug) && scope.AllowsProject(p.Id.Value))
      .OrderBy(p => p.Slug, StringComparer.Ordinal)
      .ToList();

  /// <summary>Skill que o projeto do item enxerga com aquele nome: a propria do projeto antes da
  /// compartilhada, porque e a mais especifica.</summary>
  private async Task<Skill?> FindVisibleAsync(string key, CancellationToken ct)
  {
    var (slug, name) = Split(key);
    var project = (await _projects.GetAllAsync(ct))
      .FirstOrDefault(p => string.Equals(p.Slug, slug, StringComparison.OrdinalIgnoreCase));
    if (project is null)
      return null;

    return (await _skills.FindAsync(new AllSkillsSpecification(), ct))
      .Where(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase) && s.BelongsToOrShared(project.Id.Value))
      .OrderByDescending(s => s.ProjectId.HasValue)
      .FirstOrDefault();
  }

  private CatalogSyncItem Item(
    string slug, string name, string? fileContent, string? dbContent,
    string? fileFingerprint = null, string? dbFingerprint = null, Skill? skill = null) => new()
  {
    Family = Family,
    Key = $"{slug}/{name}",
    SourcePath = SkillCatalogPath.SkillFile(slug, name),
    FileContent = fileContent,
    DbContent = dbContent,
    FileFingerprint = fileFingerprint,
    DbFingerprint = dbFingerprint,
    BaselineHash = null,
    AdditionalFilePaths = skill?.Attachments.Select(attachment => SkillCatalogPath.AttachmentFile(slug, name, attachment.Path)).ToList() ?? []
  };

  /// <summary>
  /// Impressao do lado banco: o <c>SKILL.md</c> mais cada anexo, em ordem de caminho. Sem anexo
  /// e nula, e a comparacao segue sendo a do proprio <c>SKILL.md</c>, como sempre foi.
  /// </summary>
  private static string? DbFingerprint(Skill skill)
    => skill.Attachments.Count == 0
      ? null
      : Fingerprint(skill.Content, skill.Attachments.OrderBy(a => a.Path, StringComparer.Ordinal).Select(a => (a.Path, (string?)a.Content)));

  /// <summary>Impressao do lado disco, com os MESMOS anexos que o banco declara: anexo ausente
  /// entra como ausente e faz o item divergir, que e o que leva o Apply a grava-lo.</summary>
  private static async Task<string?> FileFingerprintAsync(string fileContent, string skillDir, Skill skill, CancellationToken ct)
  {
    if (skill.Attachments.Count == 0)
      return null;

    var parts = new List<(string Path, string? Content)>();
    foreach (var attachment in skill.Attachments.OrderBy(a => a.Path, StringComparer.Ordinal))
    {
      var path = Path.Combine(skillDir, attachment.Path.Replace('/', Path.DirectorySeparatorChar));
      parts.Add((attachment.Path, File.Exists(path) ? await File.ReadAllTextAsync(path, ct) : null));
    }

    return Fingerprint(fileContent, parts);
  }

  private static string Fingerprint(string? skillMd, IEnumerable<(string Path, string? Content)> attachments)
  {
    var text = new StringBuilder(skillMd ?? string.Empty);
    foreach (var (path, content) in attachments)
      text.Append("\n--- anexo ").Append(path).Append(content is null ? " (ausente) ---" : " ---\n").Append(content);
    return text.ToString();
  }

  private static (string Slug, string Name) Split(string key)
  {
    var slash = key.IndexOf('/');
    return slash <= 0 ? (string.Empty, key) : (key[..slash], key[(slash + 1)..]);
  }

  private static async Task WriteAsync(string repoRoot, string relative, string content, CancellationToken ct)
  {
    var absolute = Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
    await File.WriteAllTextAsync(absolute, content, Utf8NoBom, ct);
  }
}
