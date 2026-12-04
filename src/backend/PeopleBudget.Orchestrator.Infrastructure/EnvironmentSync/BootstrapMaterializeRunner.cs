using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

/// <summary>
/// Processo <c>bootstrap</c> da Sincronizacao do Ambiente (RIC-280): garante que os arquivos de
/// bootstrap do projeto ativo estao renderizados no banco (o <c>AGENTS.md</c> generico da raiz e o
/// <c>.ai/&lt;slug&gt;/PROJECT.md</c>), grava todos a cada clique e apaga o aviso do sino do
/// usuario que acabou de sincronizar.
///
/// <para>Renderizar ANTES de gravar e o que faz "criar um workflow e sincronizar" chegar ao disco
/// mesmo quando a re-renderizacao do momento do cadastro falhou ou ainda nao existia (projeto
/// novo). Nada aqui roda sem o clique: e um runner, e runner so e chamado pelo servico de sync.</para>
///
/// <para>Cada clique regrava os arquivos, sem comparar com o disco: o que vale e o cadastro no
/// momento da sincronizacao, e a copia local e descartavel. Arquivo com marcador <c>{{NOME}}</c>
/// sem valor nao e gravado: o processo falha e o aviso do sino continua.</para>
/// </summary>
public sealed class BootstrapMaterializeRunner : ISyncProcessRunner
{
  private readonly IEnumerable<ICatalogSyncFamily> _families;
  private readonly ICanonicalContentHasher _hasher;
  private readonly IBootstrapDocumentService _bootstrap;

  public string Key => EnvironmentSyncCatalog.Bootstrap;

  public Task<SyncProcessOutcome?> InspectAsync(SyncContext ctx, CancellationToken ct)
    => SyncProcessInspection.InspectFamilyAsync(_families, _hasher, BootstrapDocumentSyncFamily.FamilyName, ctx, ct);

  public BootstrapMaterializeRunner(
    IEnumerable<ICatalogSyncFamily> families,
    ICanonicalContentHasher hasher,
    IBootstrapDocumentService bootstrap)
  {
    _families = families;
    _hasher = hasher;
    _bootstrap = bootstrap;
  }

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    var family = _families.FirstOrDefault(f =>
      string.Equals(f.Family, BootstrapDocumentSyncFamily.FamilyName, StringComparison.OrdinalIgnoreCase));
    if (family is null)
      return new SyncProcessOutcome(
        ESyncStatus.Failed, null, Array.Empty<string>(), "Familia 'bootstrap' nao registrada.");

    await ctx.ReportAsync(0, 0, "renderizando o AGENTS.md e o PROJECT.md do projeto");
    var rendered = await _bootstrap.RefreshProjectAsync(ctx.ProjectId, ctx.UserId, ct);
    if (rendered.Count == 0)
      return new SyncProcessOutcome(
        ESyncStatus.Skipped, null, Array.Empty<string>(),
        "Projeto sem modelos de bootstrap no banco (rode as migrations).");

    var scope = new CatalogSyncScope(ctx.UserId, ctx.ProjectId)
    {
      CapabilityProfile = ctx.CapabilityProfile,
      AccessibleProjectIds = ctx.AccessibleProjectIds
    };
    var items = (await family.ScanAsync(ctx.RepoRoot, scope, null, ct))
      .Where(i => i.DbContent is not null)
      .ToList();
    if (items.Count == 0)
      return new SyncProcessOutcome(
        ESyncStatus.Skipped, null, Array.Empty<string>(), "Nenhum arquivo de bootstrap renderizado para o projeto.");

    var written = new List<string>(items.Count);
    var refused = new List<string>();
    var index = 0;
    await ctx.ReportAsync(index, items.Count, "");
    foreach (var item in items)
    {
      var leftovers = UnresolvedPlaceholders(item.DbContent);
      if (leftovers.Count > 0)
      {
        refused.Add($"{item.SourcePath} ({string.Join(", ", leftovers)})");
        continue;
      }

      await family.ExportAsync(item, ctx.RepoRoot, ctx.UserId, ct);
      written.Add(item.SourcePath);
      await ctx.ReportAsync(++index, items.Count, item.SourcePath);
    }

    if (refused.Count > 0)
      return new SyncProcessOutcome(
        ESyncStatus.Failed, null, written,
        $"Arquivo com marcador sem valor nao foi gravado: {string.Join("; ", refused)}.");

    RemoveRetiredFiles(ctx.RepoRoot, written);
    await _bootstrap.MarkMaterializedAsync(ctx.UserId, ctx.ProjectId, ct);

    var aggregateHash = _hasher.ComputeHash(
      string.Join("\n", items.Select(i => _hasher.ComputeHash(i.DbContent))));
    return new SyncProcessOutcome(ESyncStatus.Completed, aggregateHash, written);
  }

  internal static void RemoveRetiredFiles(string root, IReadOnlyList<string> written)
  {
    var aiRoot = Path.Combine(root, ".ai");
    var projectDocument = written.FirstOrDefault(path =>
      string.Equals(Path.GetFileName(path), "PROJECT.md", StringComparison.OrdinalIgnoreCase));
    if (projectDocument is null)
      return;

    var projectDirectory = Path.GetDirectoryName(Path.Combine(root, projectDocument))!;
    DeleteIfPresent(Path.Combine(projectDirectory, "config.json"));
    DeleteIfPresent(Path.Combine(aiRoot, "config.json"));

    var retiredTemplates = Path.Combine(aiRoot, "_shared", "templates", "hooks", "config_json_validator");
    if (Directory.Exists(retiredTemplates))
    {
      DeleteIfPresent(Path.Combine(retiredTemplates, "warn-config-problems.md"));
      DeleteIfPresent(Path.Combine(retiredTemplates, "warn-agent-trio.md"));
    }
  }

  private static void DeleteIfPresent(string path)
  {
    if (File.Exists(path))
      File.Delete(path);
  }

  /// <summary>Marcadores <c>{{NOME}}</c> que sobraram no texto renderizado. Um marcador que o
  /// renderizador nao conhece chegaria ao disco literal e o modelo leria "{{WORKFLOWS}}" no lugar
  /// da lista; por isso o arquivo e recusado em vez de gravado.</summary>
  internal static IReadOnlyList<string> UnresolvedPlaceholders(string? content)
    => string.IsNullOrEmpty(content)
      ? Array.Empty<string>()
      : PlaceholderPattern.Matches(content).Select(m => m.Value).Distinct(StringComparer.Ordinal).ToList();

  private static readonly Regex PlaceholderPattern = new(@"\{\{[A-Z][A-Z0-9_]*\}\}", RegexOptions.Compiled);
}
