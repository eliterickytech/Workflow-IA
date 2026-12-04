using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Infrastructure.Realtime;

/// <summary>
/// Implementacao no-op de <see cref="IRealtimeNotifier"/>. Usada em hosts sem
/// SignalR (CLI/Workers). A API substitui por uma implementacao SignalR.
/// </summary>
public sealed class NullRealtimeNotifier : IRealtimeNotifier
{
  public Task ExecutionChangedAsync(string eventType, ExecutionSummaryDto summary, CancellationToken ct = default)
    => Task.CompletedTask;
}
