using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Base dos adapters OnActivity (RIC-179): projetam o RECORTE da atividade no CWD do
/// subprojeto. O lado DB e resolvido do Mongo pelo contexto (agentes da atividade);
/// o lado arquivo e lido POR CAMINHO na raiz-alvo (sem enumerar diretorio - arquivos
/// que o agente criou trabalhando nunca viram orfao/pending-removal). Sem baseline
/// (conteudo derivado do recorte): igual = Unchanged, diferente = Conflict e a
/// verdade (DB) reprojeta. Import/AdoptBaseline/RemoveOrphan sao no-op: a
/// proveniencia dos docs pertence ao sync do HUB e nunca e carimbada aqui.
/// </summary>
public abstract class ActivitySubsetFamilyBase : ICatalogSyncFamily
{
  private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

  public abstract string Family { get; }

  /// <summary>Resolve o lado DB do recorte: (caminho relativo, conteudo).</summary>
  protected abstract Task<IReadOnlyList<(string RelativePath, string Content)>> ResolveSubsetAsync(
    CatalogSyncScope scope,
    CatalogSyncActivityContext activity,
    CancellationToken ct);

  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(
    string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
  {
    if (activity is null)
      return Array.Empty<CatalogSyncItem>();

    var items = new List<CatalogSyncItem>();
    foreach (var (relativePath, content) in await ResolveSubsetAsync(scope, activity, ct))
    {
      var normalized = relativePath.Replace('\\', '/');
      var abs = Path.Combine(repoRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
      var fileContent = File.Exists(abs) ? await File.ReadAllTextAsync(abs, ct) : null;

      items.Add(new CatalogSyncItem
      {
        Family = Family,
        Key = normalized,
        SourcePath = normalized,
        FileContent = fileContent,
        DbContent = content,
        BaselineHash = null
      });
    }

    return items;
  }

  public Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  public async Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
  {
    if (item.DbContent is null)
      return false;

    var abs = Path.Combine(repoRoot, item.SourcePath.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    await File.WriteAllTextAsync(abs, item.DbContent, Utf8NoBom, ct);
    return true;
  }

  public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
    => Task.FromResult(false);

  public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
    => Task.FromResult(false);
}
