using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;

/// <summary>Controle de estado da Sincronizacao do Ambiente (RIC-197): UM documento
/// por <c>userId + projectId</c> na collection <c>user_sync_control</c>, com a lista
/// de processos (status + hash + targetPaths por processo). Colecao interna NAO
/// readonly (driver Mongo nao desserializa readonly).</summary>
public class UserSyncControl : Entity<Guid>
{
  public Guid UserId { get; private set; }
  public Guid ProjectId { get; private set; }
  public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;
  private List<SyncProcess> _processes = new();
  public IReadOnlyList<SyncProcess> Processes => _processes.AsReadOnly();

  private UserSyncControl() { }

  public static UserSyncControl Create(Guid userId, Guid projectId)
  {
    if (userId == Guid.Empty) throw new ArgumentException("UserId is required.", nameof(userId));
    if (projectId == Guid.Empty) throw new ArgumentException("ProjectId is required.", nameof(projectId));
    return new UserSyncControl { Id = Guid.NewGuid(), UserId = userId, ProjectId = projectId };
  }

  /// <summary>Upsert idempotente do catalogo de processos: casa por <c>Key</c> —
  /// existentes preservam status/hash e atualizam textos; novos entram Pending;
  /// processos fora do catalogo atual sao removidos.</summary>
  public void UpsertCatalog(IEnumerable<(string Key, string DisplayName, string Description, string ToolTip)> catalog)
  {
    var wanted = catalog.ToList();
    var wantedKeys = wanted.Select(c => c.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
    _processes.RemoveAll(p => !wantedKeys.Contains(p.Key));

    foreach (var item in wanted)
    {
      var existing = _processes.FirstOrDefault(p => string.Equals(p.Key, item.Key, StringComparison.OrdinalIgnoreCase));
      if (existing is null)
        _processes.Add(SyncProcess.Create(item.Key, item.DisplayName, item.Description, item.ToolTip));
      else
        existing.UpdateDisplay(item.DisplayName, item.Description, item.ToolTip);
    }

    _processes = wanted
      .Select(c => _processes.First(p => string.Equals(p.Key, c.Key, StringComparison.OrdinalIgnoreCase)))
      .ToList();
  }

  public SyncProcess? GetProcess(string key)
    => _processes.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

  public bool AllSettledWithoutFailure()
    => _processes.Count > 0 && _processes.All(p => p.Status is ESyncStatus.Completed or ESyncStatus.Skipped);

  public void Touch() => UpdatedAt = DateTime.UtcNow;
}
