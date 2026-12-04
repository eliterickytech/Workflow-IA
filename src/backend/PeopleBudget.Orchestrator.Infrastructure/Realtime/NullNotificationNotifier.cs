using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Infrastructure.Realtime;

/// <summary>
/// Implementacao no-op de <see cref="INotificationNotifier"/>. Usada em hosts sem
/// SignalR (CLI/Workers). A API substitui por uma implementacao SignalR.
/// </summary>
public sealed class NullNotificationNotifier : INotificationNotifier
{
  public Task NotificationCreatedAsync(
    string recipientUserId, NotificationDto notification, CancellationToken ct = default)
    => Task.CompletedTask;
}
