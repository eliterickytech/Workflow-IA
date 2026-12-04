using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;

/// <summary>
/// Telemetria de uma execucao de hook do harness (ma-hooks) - RIC-51.
/// Colecao propria `hook_events` (append-only): evita inflar o aggregate
/// WorkflowExecution (licao RIC-35 sobre arrays sem limite) e captura tambem
/// hooks disparados FORA de execucao (sessao livre, ExecutionId null).
/// </summary>
public class HookEvent : AggregateRoot<Guid>
{
  public string HookName { get; private set; } = default!;
  /// <summary>ok | warn | block.</summary>
  public string Status { get; private set; } = default!;
  public string? Output { get; private set; }
  public string? Error { get; private set; }
  public DateTime StartedAt { get; private set; }
  public DateTime CompletedAt { get; private set; }
  public int DurationMs { get; private set; }
  /// <summary>Guid da execucao (string) quando disparado dentro de workflow; null em sessao livre.</summary>
  public string? ExecutionId { get; private set; }
  public string? SessionId { get; private set; }
  public string? ActorUserId { get; private set; }
  public DateTime CreatedAt { get; private set; }

  /// <summary>Projeto em que o hook disparou: o da execucao, ou o projeto ativo do token da sessao.
  /// E o que permite ler a efetividade dos hooks por projeto, sem misturar o que cada produto faz.
  /// Nulo nos eventos anteriores ao campo que nao puderam ser atribuidos.</summary>
  public Guid? ProjectId { get; private set; }

  private HookEvent() { }

  public static HookEvent Create(
    string hookName,
    string status,
    string? output,
    string? error,
    DateTime? startedAt,
    DateTime? completedAt,
    string? executionId,
    string? sessionId,
    string? actorUserId,
    Guid? projectId = null)
  {
    var completed = completedAt ?? DateTime.UtcNow;
    var started = startedAt ?? completed;
    var duration = (int)Math.Max(0, (completed - started).TotalMilliseconds);
    return new HookEvent
    {
      Id = Guid.NewGuid(),
      HookName = hookName.Trim(),
      Status = status.Trim().ToLowerInvariant(),
      Output = Truncate(output, 2000),
      Error = Truncate(error, 2000),
      StartedAt = started,
      CompletedAt = completed,
      DurationMs = duration,
      ExecutionId = string.IsNullOrWhiteSpace(executionId) ? null : executionId.Trim(),
      SessionId = string.IsNullOrWhiteSpace(sessionId) ? null : sessionId.Trim(),
      ActorUserId = string.IsNullOrWhiteSpace(actorUserId) ? null : actorUserId.Trim(),
      CreatedAt = DateTime.UtcNow,
      ProjectId = projectId == Guid.Empty ? null : projectId,
    };
  }

  private static string? Truncate(string? s, int max)
    => string.IsNullOrEmpty(s) ? null : (s.Length > max ? s[..max] : s);
}
