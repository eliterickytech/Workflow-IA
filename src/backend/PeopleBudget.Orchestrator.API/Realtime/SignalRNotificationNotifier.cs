using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Push de notificacoes via OrchestratorHub, direcionado ao destinatario. Usa
/// <c>Clients.User(recipientUserId)</c>: o UserIdentifier default do SignalR e o
/// claim <c>ClaimTypes.NameIdentifier</c> — o mesmo userId gravado no JWT — entao
/// somente as conexoes do destinatario recebem o evento (sem broadcast/vazamento).
/// Frontend escuta "NotificationReceived".
/// </summary>
public sealed class SignalRNotificationNotifier : INotificationNotifier
{
  private readonly IHubContext<OrchestratorHub> _hub;
  public SignalRNotificationNotifier(IHubContext<OrchestratorHub> hub) => _hub = hub;

  public Task NotificationCreatedAsync(
    string recipientUserId, NotificationDto notification, CancellationToken ct = default)
    => _hub.Clients.User(recipientUserId).SendAsync("NotificationReceived", notification, ct);
}
