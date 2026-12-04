using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Realtime;

/// <summary>
/// Publica mudancas de execucao para clientes conectados em tempo real
/// (implementacao concreta usa SignalR na camada API). Implementacao default
/// e no-op (<c>NullRealtimeNotifier</c>) para hosts sem tempo real (CLI/Workers).
/// </summary>
public interface IRealtimeNotifier
{
  /// <summary>
  /// Notifica que uma execucao foi criada/alterada.
  /// <paramref name="eventType"/>: "ExecutionStarted" | "ExecutionChanged".
  /// </summary>
  Task ExecutionChangedAsync(
    string eventType,
    ExecutionSummaryDto summary,
    CancellationToken ct = default);
}
