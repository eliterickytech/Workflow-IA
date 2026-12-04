using System.Text;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using SubProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProject;
using SubProjectInstructionEntity = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProjectInstruction;

using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Familia "subproject-instructions" (RIC-83/RIC-191): arquivo canonico =
/// .ai/&lt;Slug do projeto&gt;/stack/&lt;StackKey&gt;/instructions/&lt;slug(Title)&gt;.md; lado DB =
/// SubProjectInstruction.Content. Category e Order sao metadados so-DB (nao vao
/// para o arquivo). A direcao da verdade vem de catalog_families (seed: DbToFile —
/// a edicao acontece na tela de Subprojetos do Portal). Projetos sem Slug e
/// subprojetos sem StackKey ficam de fora do sync. No modo Seed, arquivo sem
/// instrucao correspondente cria a instrucao (carga inicial).
/// </summary>
public sealed partial class SubProjectInstructionsCatalogSyncFamily : ICatalogSyncFamily
{
  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
  private readonly IProjectRepository _projects;

  public SubProjectInstructionsCatalogSyncFamily(IProjectRepository projects) => _projects = projects;

  public string Family => "subproject-instructions";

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

        var dir = Path.Combine(repoRoot, ".ai", project.Slug, "stack", sub.StackKey, "instructions");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byKey = new Dictionary<string, SubProjectInstructionEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in sub.Instructions)
          byKey[Slug(i.Title)] = i;

        if (Directory.Exists(dir))
        {
          foreach (var file in Directory.GetFiles(dir, "*.md"))
          {
            var fileKey = Path.GetFileNameWithoutExtension(file);
            seen.Add(Slug(fileKey));
            var fileContent = await File.ReadAllTextAsync(file, ct);
            byKey.TryGetValue(Slug(fileKey), out var db);
            items.Add(new CatalogSyncItem
            {
              Family = Family,
              Key = $"{sub.StackKey}/{fileKey}",
              SourcePath = $".ai/{project.Slug}/stack/{sub.StackKey}/instructions/{fileKey}.md",
              FileContent = fileContent,
              DbContent = db?.Content,
              BaselineHash = db?.Provenance?.ContentHash,
            });
          }
        }

        foreach (var db in sub.Instructions)
        {
          var key = Slug(db.Title);
          if (seen.Contains(key))
            continue;
          items.Add(new CatalogSyncItem
          {
            Family = Family,
            Key = $"{sub.StackKey}/{key}",
            SourcePath = db.Provenance?.SourcePath ?? ConventionPath(project.Slug, sub.StackKey, key),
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
    var (project, sub, instruction) = found.Value;

    if (instruction is null)
    {
      var fileKey = item.Key[(item.Key.IndexOf('/') + 1)..];
      var order = sub.Instructions.Any() ? sub.Instructions.Max(i => i.Order) + 1 : 1;
      sub.AddInstruction("Instrucoes", fileKey, item.FileContent, order);
      instruction = sub.Instructions.First(i => string.Equals(Slug(i.Title), Slug(fileKey), StringComparison.OrdinalIgnoreCase));
    }

    sub.ApplyInstructionSync(instruction.Id, item.FileContent, new CatalogProvenance(item.SourcePath, item.FileHash, DateTime.UtcNow, ECatalogOrigin.File));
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
    if (found is null || found.Value.Instruction is null) return false;
    var (project, sub, instruction) = found.Value;
    sub.SetInstructionProvenance(instruction!.Id, new CatalogProvenance(item.SourcePath, item.DbHash, DateTime.UtcNow, ECatalogOrigin.Portal));
    await _projects.UpdateAsync(project, ct);
    return true;
  }

  public async Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
  {
    var hash = item.FileHash ?? item.DbHash;
    if (hash is null || string.Equals(hash, item.BaselineHash, StringComparison.Ordinal)) return false;
    var found = await ResolveAsync(item, ct);
    if (found is null || found.Value.Instruction is null) return false;
    var (project, sub, instruction) = found.Value;
    sub.SetInstructionProvenance(instruction!.Id, new CatalogProvenance(item.SourcePath, hash, DateTime.UtcNow, ECatalogOrigin.File));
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

  /// <summary>Localiza (projeto, subprojeto) pelo StackKey do Key e a instrucao pelo
  /// slug do titulo. Instruction null = subprojeto existe mas o arquivo ainda nao tem
  /// instrucao correspondente (o Import do Seed cria).</summary>
  private async Task<(ProjectAggregate Project, SubProjectAggregate Sub, SubProjectInstructionEntity? Instruction)?> ResolveAsync(CatalogSyncItem item, CancellationToken ct)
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
      var instruction = sub.Instructions.FirstOrDefault(i => string.Equals(Slug(i.Title), Slug(fileKey), StringComparison.OrdinalIgnoreCase));
      return (project, sub, instruction);
    }
    return null;
  }

  /// <summary>
  /// Caminho de destino de um registro que nasceu no Portal e nunca teve arquivo.
  ///
  /// <para>Antes, a segunda passada do scan exigia <c>Provenance</c> e tirava dali o
  /// <c>SourcePath</c> — mas proveniencia so existe em registro que ja veio de arquivo.
  /// A consequencia era circular: instrucao criada pela tela nunca ganhava arquivo,
  /// porque nao tinha caminho, e nunca tinha caminho porque nunca virara arquivo.
  /// Metade do acervo (14 de 27 instrucoes) ficava so no banco, invisivel para o RAG
  /// (que indexa disco) e para a CLI (que le arquivo).</para>
  ///
  /// <para>A convencao e a mesma ja usada na primeira passada, para o que vem do disco.
  /// Depois do primeiro export o <c>ExportAsync</c> grava a proveniencia com origem
  /// <c>Portal</c> e o registro passa a seguir pelo caminho normal.</para>
  /// </summary>
  internal static string ConventionPath(string slug, string stackKey, string key)
    => $".ai/{slug}/stack/{stackKey}/instructions/{key}.md";

  internal static string Slug(string value)
  {
    var s = NonAlnum().Replace(value.Trim().ToLowerInvariant(), "-").Trim('-');
    return string.IsNullOrEmpty(s) ? "item" : s;
  }

  [GeneratedRegex("[^a-z0-9]+")]
  private static partial Regex NonAlnum();
}
