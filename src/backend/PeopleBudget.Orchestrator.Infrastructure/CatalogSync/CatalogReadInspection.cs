using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>Compartilha uma leitura por familia dentro da mesma requisicao.
/// Nunca conserva resultados entre requisicoes, usuarios ou operacoes de escrita.</summary>
public sealed class CatalogReadInspection(ICanonicalContentHasher hasher, ILogger<CatalogReadInspection>? logger = null)
{
  private readonly ConcurrentDictionary<string, Lazy<Task<IReadOnlyList<CatalogSyncItem>>>> _reads = new();
  private int _depth;
  public IDisposable Begin()
  {
    if (_depth++ == 0) _reads.Clear();
    return new InspectionScope(this);
  }
  private sealed class InspectionScope(CatalogReadInspection owner) : IDisposable
  {
    public void Dispose() { if (--owner._depth == 0) owner._reads.Clear(); }
  }
  public async Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(ICatalogSyncFamily family, string root, CatalogSyncScope scope, CancellationToken ct)
  {
    if (!scope.ReadOnly) return await family.ScanAsync(root, scope, null, ct);
    if (_depth == 0) return await ReadAsync(family, root, scope, ct);
    var key = System.Text.Json.JsonSerializer.Serialize(new {
      root, family.Family, scope.UserId, scope.ProjectId,
      access = scope.AccessibleProjectIds?.OrderBy(id => id).ToArray(),
      capabilities = scope.CapabilityProfile?.Capabilities.OrderBy(c => c, StringComparer.Ordinal).ToArray()
    });
    var pending = _reads.GetOrAdd(key, _ => new(() => ReadAsync(family, root, scope, ct)));
    try { return await pending.Value; }
    catch { _reads.TryRemove(new KeyValuePair<string, Lazy<Task<IReadOnlyList<CatalogSyncItem>>>>(key, pending)); throw; }
  }
  private async Task<IReadOnlyList<CatalogSyncItem>> ReadAsync(ICatalogSyncFamily family, string root, CatalogSyncScope scope, CancellationToken ct)
  {
    var elapsed = System.Diagnostics.Stopwatch.StartNew();
    var items = await family.ScanAsync(root, scope, null, ct);
    foreach (var item in items)
    {
      item.FileHash = item.FileComparable is null ? null : hasher.ComputeHash(item.FileComparable);
      item.DbHash = item.DbComparable is null ? null : hasher.ComputeHash(item.DbComparable);
    }
    logger?.LogInformation("CatalogSync: familia {Family}, {Count} registros inspecionados em {ElapsedMs} ms.", family.Family, items.Count, elapsed.ElapsedMilliseconds);
    return items;
  }
}
