using System.Text;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using SubProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProject;
using SubProjectDiagramEntity = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProjectDiagram;

using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "subproject-diagrams" (RIC-83/RIC-191): arquivo canonico =
/// .ai/&lt;Slug do projeto&gt;/stack/&lt;StackKey&gt;/diagram/&lt;slug(Name)&gt;.mmd; lado DB =
/// SubProjectDiagram.Content. Format e metadado so-DB. A direcao da verdade vem
/// de catalog_families (seed: DbToFile — a edicao acontece na tela de Subprojetos
/// do Portal). Projetos sem Slug e subprojetos sem StackKey ficam de fora. No modo
/// Seed, arquivo sem diagrama correspondente cria o diagrama (carga inicial).
/// </summary>
public sealed class SubProjectDiagramsCatalogSyncFamily : ICatalogSyncFamily
{
  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
  private readonly IProjectRepository _projects;

  public SubProjectDiagramsCatalogSyncFamily(IProjectRepository projects) => _projects = projects;

  public string Family => "subproject-diagrams";

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    var items = new List<CatalogSyncItem>();
    var projects = await _projects.GetAllAsync(ct);

    foreach (var project in projects)
    {
      if (string.IsNullOrWhiteSpace(project.Slug) || !scope.AllowsProject(project.Id.Value))
        continue;

      foreach (var sub in project.SubProjects)
      {
        if (string.IsNullOrWhiteSpace(sub.StackKey))
          continue;

        var dir = Path.Combine(repoRoot, ".ai", project.Slug, "stack", sub.StackKey, "diagram");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byKey = new Dictionary<string, SubProjectDiagramEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in sub.Diagrams)
          byKey[SubProjectInstructionsCatalogSyncFamily.Slug(d.Name)] = d;

        if (Directory.Exists(dir))
        {
          foreach (var file in Directory.GetFiles(dir, "*.mmd"))
          {
            var fileKey = Path.GetFileNameWithoutExtension(file);
            seen.Add(SubProjectInstructionsCatalogSyncFamily.Slug(fileKey));
            var fileContent = await File.ReadAllTextAsync(file, ct);
            byKey.TryGetValue(SubProjectInstructionsCatalogSyncFamily.Slug(fileKey), out var db);
            items.Add(new CatalogSyncItem
            {
              Family = Family,
              Key = $"{sub.StackKey}/{fileKey}",
              SourcePath = $".ai/{project.Slug}/stack/{sub.StackKey}/diagram/{fileKey}.mmd",
              FileContent = fileContent,
              DbContent = db?.Content,
              BaselineHash = db?.Provenance?.ContentHash,
            });
          }
        }

        foreach (var db in sub.Diagrams)
        {
          var key = SubProjectInstructionsCatalogSyncFamily.Slug(db.Name);
          if (seen.Contains(key))
            continue;
          items.Add(new CatalogSyncItem
          {
            Family = Family,
            Key = $"{sub.StackKey}/{key}",
            SourcePath = db.Provenance?.SourcePath
              ?? $".ai/{project.Slug}/stack/{sub.StackKey}/diagram/{key}.mmd",
            FileContent = null,
            DbContent = db.Content,
            BaselineHash = db.Provenance?.ContentHash,
          });
        }
      }
    }

    return items;
  }

  public async Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.FileContent is null || item.FileHash is null) return false;
    var found = await ResolveAsync(item, ct);
    if (found is null) return false;
    var (project, sub, diagram) = found.Value;

    if (diagram is null)
    {
      var fileKey = item.Key[(item.Key.IndexOf('/') + 1)..];
      sub.AddDiagram(fileKey, item.FileContent, "mermaid");
      diagram = sub.Diagrams.First(d => string.Equals(
        SubProjectInstructionsCatalogSyncFamily.Slug(d.Name),
        SubProjectInstructionsCatalogSyncFamily.Slug(fileKey),
        StringComparison.OrdinalIgnoreCase));
    }

    sub.ApplyDiagramSync(diagram.Id, item.FileContent, new CatalogProvenance(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File));
    await _projects.UpdateAsync(project, ct);
    return true;
  }

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null || item.DbHash is null) return false;
    var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    await File.WriteAllTextAsync(abs, item.DbContent, Utf8NoBom, ct);
    var found = await ResolveAsync(item, ct);
    if (found is null || found.Value.Diagram is null) return false;
    var (project, sub, diagram) = found.Value;
    sub.SetDiagramProvenance(diagram!.Id, new CatalogProvenance(item.SourcePath, item.DbHash, DateTime.UtcNow, ECatalogOrigin.Portal));
    await _projects.UpdateAsync(project, ct);
    return true;
  }

  public async Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
  {
    var hash = item.FileHash ?? item.DbHash;
    if (hash is null || string.Equals(hash, item.BaselineHash, StringComparison.Ordinal)) return false;
    var found = await ResolveAsync(item, ct);
    if (found is null || found.Value.Diagram is null) return false;
    var (project, sub, diagram) = found.Value;
    sub.SetDiagramProvenance(diagram!.Id, new CatalogProvenance(item.SourcePath, hash, DateTime.UtcNow, ECatalogOrigin.File));
    await _projects.UpdateAsync(project, ct);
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

  /// <summary>Localiza (projeto, subprojeto) pelo StackKey do Key e o diagrama pelo
  /// slug do nome. Diagram null = subprojeto existe mas o arquivo ainda nao tem
  /// diagrama correspondente (o Import do Seed cria).</summary>
  private async Task<(ProjectAggregate Project, SubProjectAggregate Sub, SubProjectDiagramEntity? Diagram)?> ResolveAsync(CatalogSyncItem item, CancellationToken ct)
  {
    var slash = item.Key.IndexOf('/');
    if (slash < 0) return null;
    var stackKey = item.Key[..slash];
    var fileKey = item.Key[(slash + 1)..];

    var projects = await _projects.GetAllAsync(ct);
    foreach (var project in projects)
    {
      var sub = project.SubProjects.FirstOrDefault(s => string.Equals(s.StackKey, stackKey, StringComparison.OrdinalIgnoreCase));
      if (sub is null) continue;
      var diagram = sub.Diagrams.FirstOrDefault(d => string.Equals(
        SubProjectInstructionsCatalogSyncFamily.Slug(d.Name),
        SubProjectInstructionsCatalogSyncFamily.Slug(fileKey),
        StringComparison.OrdinalIgnoreCase));
      return (project, sub, diagram);
    }
    return null;
  }
}
