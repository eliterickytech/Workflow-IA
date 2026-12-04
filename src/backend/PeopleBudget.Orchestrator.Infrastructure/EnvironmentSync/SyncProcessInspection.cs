using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

internal static class SyncProcessInspection
{
  public static async Task<SyncProcessOutcome?> InspectFamilyAsync(IEnumerable<ICatalogSyncFamily> families,
    ICanonicalContentHasher hasher, string familyName, SyncContext context, CancellationToken ct)
  {
    var family = families.FirstOrDefault(f => f.Family == familyName);
    if (family is null) return new(ESyncStatus.Pending, null, [], "Familia de sincronizacao nao registrada.");
    var scope = new CatalogSyncScope(context.UserId, context.ProjectId)
    {
      CapabilityProfile = context.CapabilityProfile,
      AccessibleProjectIds = context.AccessibleProjectIds,
      ReadOnly = true
    };
    var items = context.Inspection is null ? await family.ScanAsync(context.RepoRoot, scope, null, ct)
      : await context.Inspection.ScanAsync(family, context.RepoRoot, scope, ct);
    if (items.Count == 0) return new(ESyncStatus.Skipped, null, []);
    var pending = items.Count(i => i.FileComparable is null || i.DbComparable is null
      || (context.Inspection is not null ? i.FileHash != i.DbHash : hasher.Canonicalize(i.FileComparable) != hasher.Canonicalize(i.DbComparable)));
    return new(pending > 0 ? ESyncStatus.Pending : ESyncStatus.Completed, null,
      items.Where(i => i.DbContent is not null).Select(i => i.SourcePath).ToList(), DriftCount: pending);
  }
}
