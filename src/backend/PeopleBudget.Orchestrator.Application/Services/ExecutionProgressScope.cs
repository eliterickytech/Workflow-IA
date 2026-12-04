using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Escopo por tentativa, isolado entre ramos via ExecutionContext/AsyncLocal.
/// Ref.: https://devblogs.microsoft.com/dotnet/configureawait-faq/
/// Publica somente quando houve mudanca, no maximo a cada dois segundos.
/// </summary>
public sealed class ExecutionProgressScope : IDisposable
{
  private static readonly AsyncLocal<ExecutionProgressScope?> Ambient = new();
  public static ExecutionProgressScope? Current => Ambient.Value;
  private readonly ExecutionProgressScope? _previous;
  private readonly IExecutionProgressStore _store;
  private readonly ILogger _logger;
  private readonly object _gate = new();
  private readonly CancellationTokenSource _stop = new();
  private readonly Task _pump;
  private ExecutionProgressSnapshot _snapshot;
  private long _version = 1;
  private long _savedVersion;

  public static ExecutionProgressScope? Begin(
    IExecutionProgressStore? store, Guid executionId, int stepOrder, string agentName, ILogger logger)
    => store is null ? null : new(store, executionId, stepOrder, agentName, logger);

  private ExecutionProgressScope(IExecutionProgressStore store, Guid executionId, int stepOrder, string agentName, ILogger logger)
  {
    _previous = Ambient.Value;
    _store = store;
    _logger = logger;
    var now = DateTime.UtcNow;
    _snapshot = new(Guid.NewGuid().ToString("N"), executionId.ToString("D"), stepOrder, agentName,
      now, now, null, "Running", "RegisteringStep", null, null, null, 0, null,
      [new("RegisteringStep", now, null)]);
    Ambient.Value = this;
    _pump = PumpAsync();
  }

  public ExecutionProgressSnapshot Snapshot { get { lock (_gate) return _snapshot; } }

  public void SetCliTelemetry(CliExecutionTelemetry telemetry)
  {
    lock (_gate)
    {
      if (_snapshot.EndedAt is not null) return;
      _snapshot = _snapshot with { Cli = telemetry, UpdatedAt = DateTime.UtcNow };
      _version++;
    }
  }

  public void SetPhase(string phase)
  {
    lock (_gate)
    {
      if (_snapshot.EndedAt is not null || _snapshot.Phase == phase) return;
      var now = DateTime.UtcNow;
      var phases = _snapshot.Phases.ToList();
      phases[^1] = phases[^1] with { EndedAt = now };
      phases.Add(new(phase, now, null));
      _snapshot = _snapshot with {
        Phase = phase, UpdatedAt = now, Phases = phases.TakeLast(64).ToArray(), CurrentAction = null,
        OmittedPhases = _snapshot.OmittedPhases + Math.Max(0, phases.Count - 64)
      };
      _version++;
    }
  }

  public void CliStarted()
  {
    lock (_gate)
    {
      if (_snapshot.Phase == "StartingCli") SetPhase("WaitingForOutput");
      _snapshot = _snapshot with { CliStartedAt = _snapshot.CliStartedAt ?? _snapshot.FirstOutputAt ?? DateTime.UtcNow };
      _version++;
    }
  }

  public void SetActiveAgent(string name)
  {
    lock (_gate)
    {
      if (_snapshot.EndedAt is not null) return;
      _snapshot = _snapshot with { ActiveAgentName = name, UpdatedAt = DateTime.UtcNow };
      _version++;
    }
  }

  public void ObserveResponse()
  {
    lock (_gate)
    {
      if (_snapshot.EndedAt is not null || _snapshot.FirstResponseAt is not null) return;
      _snapshot = _snapshot with { FirstResponseAt = DateTime.UtcNow };
      _version++;
    }
  }

  public void ObserveOutput(string? action = null, bool toolCall = false)
  {
    lock (_gate)
    {
      if (_snapshot.EndedAt is not null) return;
      var now = DateTime.UtcNow;
      _snapshot = _snapshot with {
        FirstOutputAt = _snapshot.FirstOutputAt ?? now, LastOutputAt = now, UpdatedAt = now,
        ToolCalls = _snapshot.ToolCalls + (toolCall ? 1 : 0),
        CurrentAction = action ?? _snapshot.CurrentAction
      };
      _version++;
    }
  }

  public async Task CompleteAsync(string status)
  {
    lock (_gate)
    {
      var now = DateTime.UtcNow;
      var phases = _snapshot.Phases.ToArray();
      phases[^1] = phases[^1] with { EndedAt = now };
      _snapshot = _snapshot with { Status = status, EndedAt = now, UpdatedAt = now, Phases = phases };
      _version++;
    }
    _stop.Cancel();
    await _pump.ConfigureAwait(false);
    await SaveAsync().ConfigureAwait(false);
    var snapshot = Snapshot;
    _logger.LogInformation("Execution progress: execution={Execution} step={Step} run={Run} status={Status} durationMs={Duration} toolCalls={Tools}",
      snapshot.ExecutionId, snapshot.StepOrder, snapshot.RunId, status,
      (snapshot.EndedAt - snapshot.StartedAt)?.TotalMilliseconds, snapshot.ToolCalls);
  }

  private async Task PumpAsync()
  {
    using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
    try
    {
      await SaveAsync().ConfigureAwait(false);
      while (await timer.WaitForNextTickAsync(_stop.Token).ConfigureAwait(false))
        await SaveAsync().ConfigureAwait(false);
    }
    catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
  }

  private async Task SaveAsync()
  {
    ExecutionProgressSnapshot snapshot;
    long version;
    lock (_gate)
    {
      version = _version;
      if (version == _savedVersion) return;
      snapshot = _snapshot with { Sequence = _version };
    }
    try
    {
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
      await _store.SaveAsync(snapshot, timeout.Token).ConfigureAwait(false);
      lock (_gate) _savedVersion = version;
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Falha ao publicar progresso da execucao {Execution}", snapshot.ExecutionId);
    }
  }

  public void Dispose()
  {
    Ambient.Value = _previous;
    _stop.Cancel();
    _stop.Dispose();
  }
}
