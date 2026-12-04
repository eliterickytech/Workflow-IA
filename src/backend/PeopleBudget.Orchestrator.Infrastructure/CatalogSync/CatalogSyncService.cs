using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <inheritdoc cref="ICatalogSyncService" />
public sealed class CatalogSyncService : ICatalogSyncService
{
  private static readonly TimeSpan LockTtl = TimeSpan.FromMinutes(5);

  private readonly CatalogReadInspection? _inspection;
  private readonly IRepoRootResolver _repoRoot;
  private readonly ICanonicalContentHasher _hasher;
  private readonly ICatalogSyncStore _store;
  private readonly ICatalogFamilyRepository _definitions;
  private readonly IReadOnlyList<ICatalogSyncFamily> _families;
  private readonly ILogger<CatalogSyncService> _logger;

  public CatalogSyncService(
    IRepoRootResolver repoRoot,
    ICanonicalContentHasher hasher,
    ICatalogSyncStore store,
    ICatalogFamilyRepository definitions,
    IEnumerable<ICatalogSyncFamily> families,
    ILogger<CatalogSyncService> logger, CatalogReadInspection? inspection = null)
  {
    _inspection = inspection;
    _repoRoot = repoRoot;
    _hasher = hasher;
    _store = store;
    _definitions = definitions;
    _families = families.ToList();
    _logger = logger;
  }

  public async Task<CatalogSyncStatus> GetStatusAsync(CatalogSyncScope scope, CancellationToken ct = default)
  {
    using var inspectionScopeLifetime = _inspection?.Begin();
    var root = _repoRoot.Resolve();
    var lastApplied = await _store.LastAppliedAtAsync(scope, ct);
    if (root is null) return new(false, null, [], lastApplied);
    var definitions = (await _definitions.ListAsync(null, ct)).ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);
    var families = new List<CatalogFamilyStatus>();
    var inspectionScope = scope with { ReadOnly = true };
    foreach (var family in _families)
    {
      if (!TryResolveDefinition(family, definitions, null, false, out _)) continue;
      var items = _inspection is null ? await family.ScanAsync(root, inspectionScope, null, ct) : await _inspection.ScanAsync(family, root, inspectionScope, ct);
      var drift = 0;
      var parts = new List<string>();
      foreach (var item in items)
      {
        var fileHash = item.FileHash ?? (item.FileComparable is null ? null : _hasher.ComputeHash(item.FileComparable));
        var dbHash = item.DbHash ?? (item.DbComparable is null ? null : _hasher.ComputeHash(item.DbComparable));
        if (CatalogDriftClassifier.Classify(fileHash, dbHash, item.BaselineHash) != ECatalogDriftKind.Unchanged) drift++;
        parts.Add($"{item.Key}:{fileHash ?? "-"}:{dbHash ?? "-"}");
      }
      families.Add(new(family.Family, _hasher.ComputeHash(string.Join("\n", parts.OrderBy(p => p, StringComparer.Ordinal))), items.Count, drift));
    }
    return new(true, DateTime.UtcNow, families, lastApplied);
  }

  public async Task<CatalogSyncRunResult> RunAsync(
    ECatalogSyncMode mode,
    Guid actor,
    CatalogSyncScope scope,
    ESyncDirection? direction = null,
    CatalogSyncActivityContext? activity = null,
    CancellationToken ct = default)
  {
    var runId = Guid.NewGuid();
    var startedAt = DateTime.UtcNow;

    var root = string.IsNullOrWhiteSpace(activity?.TargetRoot)
      ? _repoRoot.Resolve()
      : activity!.TargetRoot;
    if (root is null)
    {
      _logger.LogWarning("CatalogSync: raiz do repo (.ai/) nao resolvida; execucao no-op.");
      return new CatalogSyncRunResult(runId, mode, false,
        Array.Empty<CatalogSyncItemResult>(), new Dictionary<string, int>());
    }

    if (mode == ECatalogSyncMode.Seed)
      await EnsureSeedDefinitionsAsync(actor, ct);

    var definitionsByName = (await _definitions.ListAsync(null, ct))
      .ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);

    var lockHolder = runId.ToString();
    var acquired = false;
    if (mode != ECatalogSyncMode.DryRun)
    {
      acquired = await _store.TryAcquireLockAsync(scope, lockHolder, LockTtl, ct);
      if (!acquired)
        throw new InvalidOperationException("Ja existe uma sincronizacao em andamento neste escopo.");
    }

    try
    {
      await _store.StartRunAsync(new CatalogSyncRunDocument
      {
        Id = runId,
        UserId = scope.UserId,
        ProjectId = scope.ProjectId,
        Mode = mode,
        StartedAt = startedAt,
        ExecutedBy = actor
      }, ct);

      var results = new List<CatalogSyncItemResult>();
      var runItems = new List<CatalogRunItemDocument>();
      var familyStatuses = new List<CatalogFamilyStatusDocument>();

      foreach (var family in _families)
      {
        if ((scope.OnlyFamily is not null && !string.Equals(family.Family, scope.OnlyFamily, StringComparison.OrdinalIgnoreCase))
          || !TryResolveDefinition(family, definitionsByName, direction, activity is not null, out var definition))
          continue;

        var items = await family.ScanAsync(root, scope, activity, ct);
        var driftCount = 0;
        var aggregateParts = new List<string>(items.Count);

        var itemIndex = 0;
        var report = scope.ReportItemProgress;
        if (report is not null) await report(itemIndex, items.Count, "");
        foreach (var item in items)
        {
          item.FileHash = item.FileComparable is null ? null : _hasher.ComputeHash(item.FileComparable);
          item.DbHash = item.DbComparable is null ? null : _hasher.ComputeHash(item.DbComparable);
          item.Kind = CatalogDriftClassifier.Classify(item.FileHash, item.DbHash, item.BaselineHash);

          if (item.Kind != ECatalogDriftKind.Unchanged)
            driftCount++;
          aggregateParts.Add($"{item.Key}:{item.FileHash ?? "-"}:{item.DbHash ?? "-"}");

          var planned = mode == ECatalogSyncMode.Seed
            ? CatalogSyncActionPlanner.PlanSeed(item.Kind, item.FileHash is not null)
            : CatalogSyncActionPlanner.Plan(item.Kind, definition.Direction);

          if (definition.Direction == ESyncDirection.Bidirectional
            && ((direction == ESyncDirection.FileToDb && planned == ECatalogSyncAction.Export)
              || (direction == ESyncDirection.DbToFile && planned == ECatalogSyncAction.Import)))
            continue;

          var action = await ExecuteItemAsync(mode, family, item, planned, root, actor, ct);
          if (report is not null && action is "none" or "import" or "export")
            await report(++itemIndex, items.Count, item.SourcePath);

          results.Add(new CatalogSyncItemResult(family.Family, item.Key, item.Kind, action));
          runItems.Add(new CatalogRunItemDocument
          {
            FamilyId = definition.Id.Value,
            ItemKey = item.Key,
            Kind = item.Kind,
            Action = action
          });
        }

        var aggregateHash = _hasher.ComputeHash(
          string.Join("\n", aggregateParts.OrderBy(p => p, StringComparer.Ordinal)));
        familyStatuses.Add(new CatalogFamilyStatusDocument
        {
          FamilyId = definition.Id.Value,
          AggregateHash = aggregateHash,
          TotalCount = items.Count,
          DriftCount = driftCount,
          LastScannedAt = startedAt
        });
      }

      var counts = results
        .GroupBy(r => r.Kind.ToString())
        .ToDictionary(g => g.Key, g => g.Count());

      if (activity is null && scope.OnlyFamily is null)
        await _store.SaveStatusAsync(scope, familyStatuses, startedAt, ct);
      await _store.CompleteRunAsync(runId, runItems, DateTime.UtcNow, ct);

      return new CatalogSyncRunResult(runId, mode, true, results, counts);
    }
    finally
    {
      if (acquired)
        await _store.ReleaseLockAsync(scope, lockHolder, ct);
    }
  }

  /// <summary>Upsert-se-ausente das definicoes de familia no modo Seed (RIC-191):
  /// familia registrada em codigo sem linha em catalog_families ganha a definicao
  /// default de <see cref="CatalogFamilyDefaults"/> — a carga inicial nao depende de
  /// migration. Definicao existente nunca e alterada (politica continua no banco).</summary>
  private async Task EnsureSeedDefinitionsAsync(Guid actor, CancellationToken ct)
  {
    var existing = (await _definitions.ListAsync(null, ct))
      .Select(d => d.Name)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    foreach (var family in _families)
    {
      if (existing.Contains(family.Family) || !CatalogFamilyDefaults.TryGet(family.Family, out var defaults))
        continue;

      await _definitions.AddAsync(
        CatalogFamily.Create(family.Family, defaults.DisplayName, defaults.Direction, defaults.Trigger, actor), ct);
      _logger.LogInformation(
        "CatalogSync: definicao da familia '{Family}' criada pelo Seed ({Direction}/{Trigger}).",
        family.Family, defaults.Direction, defaults.Trigger);
    }
  }

  private bool TryResolveDefinition(
    ICatalogSyncFamily family,
    IReadOnlyDictionary<string, CatalogFamily> definitionsByName,
    ESyncDirection? direction,
    bool activityRun,
    out CatalogFamily definition)
  {
    if (!definitionsByName.TryGetValue(family.Family, out definition!))
    {
      _logger.LogWarning(
        "CatalogSync: familia '{Family}' sem definicao em catalog_families; pulada (rode as migrations).",
        family.Family);
      return false;
    }

    if (!definition.IsActive)
    {
      _logger.LogInformation("CatalogSync: familia '{Family}' inativa; pulada.", family.Family);
      return false;
    }

    var requiredTrigger = activityRun ? ESyncTrigger.OnActivity : ESyncTrigger.Always;
    if (definition.Trigger != requiredTrigger)
      return false;

    if (direction.HasValue && definition.Direction != direction.Value && definition.Direction != ESyncDirection.Bidirectional)
      return false;

    return true;
  }

  /// <summary>
  /// Aplica um item e converte falha dele em resultado, nao em fim de execucao.
  ///
  /// <para>Sem esta fronteira, um unico item defeituoso derruba o <c>foreach</c> de TODAS as
  /// familias: o run morre antes de <c>SaveStatusAsync</c>/<c>CompleteRunAsync</c>, o catalogo
  /// inteiro congela no ultimo estado bom e nada disso aparece na tela — so no log de quem
  /// estiver olhando. Foi o que aconteceu quando a RIC-248 moveu as memorias de pasta sem
  /// mover o dono no banco: o E11000 da primeira memoria parou o sincronizador por dias.</para>
  ///
  /// <para>Cancelamento NAO e engolido: estourar o orcamento do warm-up e falha do run, nao
  /// defeito do item — tratar como item ruim marcaria centenas de itens saudaveis como erro.</para>
  /// </summary>
  private async Task<string> ExecuteItemAsync(
    ECatalogSyncMode mode,
    ICatalogSyncFamily family,
    CatalogSyncItem item,
    ECatalogSyncAction planned,
    string root,
    Guid actor,
    CancellationToken ct)
  {
    try
    {
      return await ExecuteAsync(mode, family, item, planned, root, actor, ct);
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch (Exception exception)
    {
      _logger.LogError(
        exception,
        "CatalogSync: item {Family}/{Key} falhou em {Planned}; run segue nos demais.",
        family.Family, item.Key, planned);
      return "failed";
    }
  }

  private static async Task<string> ExecuteAsync(
    ECatalogSyncMode mode,
    ICatalogSyncFamily family,
    CatalogSyncItem item,
    ECatalogSyncAction planned,
    string root,
    Guid actor,
    CancellationToken ct)
  {
    if (mode == ECatalogSyncMode.DryRun)
      return CatalogSyncActionPlanner.ToLabel(planned);

    if (mode == ECatalogSyncMode.Prune)
    {
      if (planned != ECatalogSyncAction.PendingRemoval)
        return "none";
      return await family.RemoveOrphanAsync(item, root, ct) ? "pruned" : "skipped";
    }

    if (mode == ECatalogSyncMode.Apply && planned == ECatalogSyncAction.PendingRemoval && family.RemovesOrphansOnApply)
      return await family.RemoveOrphanAsync(item, root, ct) ? "pruned" : "skipped";

    var applied = planned switch
    {
      ECatalogSyncAction.Import => await family.ImportAsync(item, root, actor, ct),
      ECatalogSyncAction.Export => await family.ExportAsync(item, root, actor, ct),
      ECatalogSyncAction.None => await family.AdoptBaselineAsync(item, root, actor, ct),
      _ => true
    };

    if (!applied && planned is ECatalogSyncAction.Import or ECatalogSyncAction.Export)
      return "skipped";
    return CatalogSyncActionPlanner.ToLabel(planned);
  }
}
