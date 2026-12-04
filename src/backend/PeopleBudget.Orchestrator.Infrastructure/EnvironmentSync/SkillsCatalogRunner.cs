using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

/// <summary>
/// Processo <c>skills-catalog</c> (RIC-281): projeta em <c>.ai/&lt;slug&gt;/skills/</c> as skills que o
/// projeto ativo enxerga, pela familia <c>skills</c>, e remove a pasta antiga
/// <c>.ai/_shared/skills/</c> quando ela ainda existe no disco.
///
/// <para>A remocao da pasta antiga e deliberada e autorizada pelo operador (RIC-281, regra 6.7):
/// ela deixou de ser versionada e de ser escrita por qualquer familia. Deixa-la la seria manter
/// uma segunda copia que ninguem atualiza — exatamente o que a RIC-227 mostrou dar errado.</para>
/// </summary>
public sealed class SkillsCatalogRunner : ISyncProcessRunner
{
  private const string LegacyFolder = ".ai/_shared/skills";

  private readonly IEnumerable<ICatalogSyncFamily> _families;
  private readonly ICanonicalContentHasher _hasher;
  private readonly ILogger<SkillsCatalogRunner> _logger;

  public string Key => EnvironmentSyncCatalog.SkillsCatalog;

  public async Task<SyncProcessOutcome?> InspectAsync(SyncContext ctx, CancellationToken ct)
  {
    var result = await SyncProcessInspection.InspectFamilyAsync(_families, _hasher, SkillsCatalogSyncFamily.FamilyName, ctx, ct);
    return Directory.Exists(Path.Combine(ctx.RepoRoot, LegacyFolder)) && result is not null
      ? result with { Status = ESyncStatus.Pending } : result;
  }

  public SkillsCatalogRunner(
    IEnumerable<ICatalogSyncFamily> families,
    ICanonicalContentHasher hasher,
    ILogger<SkillsCatalogRunner> logger)
  {
    _families = families;
    _hasher = hasher;
    _logger = logger;
  }

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    var family = _families.FirstOrDefault(f =>
      string.Equals(f.Family, SkillsCatalogSyncFamily.FamilyName, StringComparison.OrdinalIgnoreCase));
    if (family is null)
      return new SyncProcessOutcome(ESyncStatus.Failed, null, Array.Empty<string>(), "Familia 'skills' nao registrada.");

    RemoveLegacyFolder(ctx.RepoRoot);

    var scope = new CatalogSyncScope(ctx.UserId, ctx.ProjectId)
    {
      CapabilityProfile = ctx.CapabilityProfile,
      AccessibleProjectIds = ctx.AccessibleProjectIds
    };
    var scanned = await family.ScanAsync(ctx.RepoRoot, scope, null, ct);
    await RemoveStaleSkillsAsync(family, scanned, ctx.RepoRoot, ct);

    var items = scanned
      .Where(i => i.DbContent is not null)
      .ToList();
    if (items.Count == 0)
      return new SyncProcessOutcome(
        ESyncStatus.Skipped, null, Array.Empty<string>(), "Nenhuma skill aplicavel ao projeto ativo.");

    var total = items.Sum(item => 1 + item.AdditionalFilePaths.Count);
    var index = 0;
    await ctx.ReportAsync(index, total, "");
    foreach (var item in items)
    {
      var drift = item.FileContent is null
        || _hasher.Canonicalize(item.FileComparable) != _hasher.Canonicalize(item.DbComparable);
      if (drift)
        await family.ExportAsync(item, ctx.RepoRoot, ctx.UserId, ct);
      await ctx.ReportAsync(++index, total, item.SourcePath);
      foreach (var attachment in item.AdditionalFilePaths)
        await ctx.ReportAsync(++index, total, attachment);
    }

    var aggregateHash = _hasher.ComputeHash(string.Join("\n", items.Select(i => _hasher.ComputeHash(i.DbContent))));
    return new SyncProcessOutcome(ESyncStatus.Completed, aggregateHash, items.Select(i => i.SourcePath).ToList());
  }

  /// <summary>
  /// Apaga de <c>.ai/&lt;slug&gt;/skills/</c> a pasta da skill que o projeto nao enxerga mais: o
  /// item tem arquivo e nao tem banco. A pasta e projecao, a verdade e o banco. Ate aqui o runner
  /// ignorava esses itens e so a limpeza por alvos do proprio usuario podia remove-los, entao a
  /// skill apagada no Portal continuava no disco sempre que a pessoa nao a tivesse gravado antes.
  /// </summary>
  private async Task RemoveStaleSkillsAsync(
    ICatalogSyncFamily family, IReadOnlyList<CatalogSyncItem> scanned, string repoRoot, CancellationToken ct)
  {
    foreach (var stale in scanned.Where(i => i.FileContent is not null && i.DbContent is null))
    {
      try
      {
        if (await family.RemoveOrphanAsync(stale, repoRoot, ct))
          _logger.LogInformation("Skills: {Skill} saiu do projeto; pasta removida.", stale.Key);
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
      {
        _logger.LogWarning(ex, "Skills: nao consegui remover a pasta da skill {Skill}.", stale.Key);
      }
    }
  }

  private void RemoveLegacyFolder(string repoRoot)
  {
    var legacy = Path.Combine(repoRoot, LegacyFolder.Replace('/', Path.DirectorySeparatorChar));
    if (!Directory.Exists(legacy))
      return;

    try
    {
      Directory.Delete(legacy, recursive: true);
      _logger.LogInformation("Skills: pasta antiga {Folder} removida; as skills agora vivem em .ai/<slug>/skills/.", LegacyFolder);
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
      _logger.LogWarning(ex, "Skills: nao consegui remover a pasta antiga {Folder}.", LegacyFolder);
    }
  }
}
