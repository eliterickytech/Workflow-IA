using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Broadcast de eventos de gate via OrchestratorHub. Frontend escuta
/// "GatePending" e "GateDecided" para atualizar a timeline em tempo real.
/// </summary>
public sealed class SignalRGateNotifier : IGateNotifier
{
  private readonly IHubContext<OrchestratorHub> _hub;
  public SignalRGateNotifier(IHubContext<OrchestratorHub> hub) => _hub = hub;

  public Task GatePendingAsync(ExecutionGateDto gate, CancellationToken ct = default) =>
    _hub.Clients.All.SendAsync("GatePending", gate, ct);

  public Task GateDecidedAsync(ExecutionGateDto gate, CancellationToken ct = default) =>
    _hub.Clients.All.SendAsync("GateDecided", gate, ct);
}
