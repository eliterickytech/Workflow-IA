using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;

/// <summary>Um processo do catalogo da Sincronizacao do Ambiente (subdoc embarcado
/// em <see cref="UserSyncControl"/>, com <c>_id</c> CSUUID proprio como todo elemento
/// de array em users/user_sync_control). <c>Key</c> e a identidade estavel para o
/// upsert idempotente; <c>TargetPaths</c> sao os arquivos que o processo grava (a
/// QUANTIDADE deles alimenta o contador N de M da tela).</summary>
public class SyncProcess
{
  public Guid Id { get; private set; }
  public string Key { get; private set; } = string.Empty;
  public string DisplayName { get; private set; } = string.Empty;
  public string Description { get; private set; } = string.Empty;
  public string ToolTip { get; private set; } = string.Empty;
  public ESyncStatus Status { get; private set; } = ESyncStatus.Pending;
  public string? ContentHash { get; private set; }
  private List<string> _targetPaths = new();
  public IReadOnlyList<string> TargetPaths => _targetPaths.AsReadOnly();
  public string? Error { get; private set; }
  public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

  private SyncProcess() { }

  public static SyncProcess Create(string key, string displayName, string description, string toolTip)
  {
    if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Key is required.", nameof(key));
    return new SyncProcess
    {
      Id = Guid.NewGuid(),
      Key = key.Trim(),
      DisplayName = displayName,
      Description = description,
      ToolTip = toolTip,
      Status = ESyncStatus.Pending,
    };
  }

  /// <summary>Atualiza os textos exibidos sem perder status/hash (catalogo pode
  /// evoluir entre versoes; a identidade e o <see cref="Key"/>).</summary>
  public void UpdateDisplay(string displayName, string description, string toolTip)
  {
    DisplayName = displayName;
    Description = description;
    ToolTip = toolTip;
  }

  public void MarkRunning()
  {
    Status = ESyncStatus.Running;
    Error = null;
    UpdatedAt = DateTime.UtcNow;
  }

  public void MarkCompleted(string? contentHash, IEnumerable<string> targetPaths)
  {
    Status = ESyncStatus.Completed;
    ContentHash = contentHash;
    _targetPaths = targetPaths.ToList();
    Error = null;
    UpdatedAt = DateTime.UtcNow;
  }

  public void MarkSkipped(string? reason = null)
  {
    Status = ESyncStatus.Skipped;
    Error = reason;
    UpdatedAt = DateTime.UtcNow;
  }

  public void MarkFailed(string error, IEnumerable<string>? targetPaths = null)
  {
    Status = ESyncStatus.Failed;
    Error = error;
    if (targetPaths is not null) _targetPaths = targetPaths.ToList();
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Volta para Pending (hash divergiu ou re-sync solicitado).</summary>
  public void MarkPending()
  {
    Status = ESyncStatus.Pending;
    Error = null;
    UpdatedAt = DateTime.UtcNow;
  }
}
