using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Realtime;

/// <summary>
/// Publica notificacoes para o destinatario conectado em tempo real (implementacao
/// concreta usa SignalR na camada API, direcionada ao usuario via Clients.User).
/// Implementacao default e no-op (<c>NullNotificationNotifier</c>) para hosts sem
/// tempo real (CLI/Workers).
/// </summary>
public interface INotificationNotifier
{
  /// <summary>Notifica o destinatario que recebeu uma nova notificacao. O frontend
  /// escuta "NotificationReceived" e atualiza o sino (badge + lista).</summary>
  Task NotificationCreatedAsync(
    string recipientUserId,
    NotificationDto notification,
    CancellationToken ct = default);
}
