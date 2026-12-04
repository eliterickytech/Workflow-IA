using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Implementacao SignalR de <see cref="IRealtimeNotifier"/>: envia o evento
/// para todos os clientes conectados ao <see cref="OrchestratorHub"/>.
/// </summary>
public sealed class SignalRRealtimeNotifier : IRealtimeNotifier
{
  private readonly IHubContext<OrchestratorHub> _hub;

  public SignalRRealtimeNotifier(IHubContext<OrchestratorHub> hub)
  {
    _hub = hub;
  }

  public Task ExecutionChangedAsync(string eventType, ExecutionSummaryDto summary, CancellationToken ct = default)
    => _hub.Clients.All.SendAsync(eventType, summary, ct);
}
