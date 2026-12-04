using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Notifications;

/// <summary>
/// Marca UMA notificacao como lida. So o proprio destinatario pode marcar: se a
/// notificacao nao existir ou nao pertencer ao usuario, retorna <c>false</c>.
/// </summary>
public record MarkNotificationReadCommand(Guid UserId, Guid NotificationId) : IRequest<bool>;

public class MarkNotificationReadCommandHandler
  : IRequestHandler<MarkNotificationReadCommand, bool>
{
  private readonly INotificationRepository _repository;

  public MarkNotificationReadCommandHandler(INotificationRepository repository)
    => _repository = repository;

  public async Task<bool> Handle(MarkNotificationReadCommand command, CancellationToken ct)
  {
    var notification = await _repository.GetByIdAsync(new NotificationId(command.NotificationId), ct);
    if (notification == null || notification.UserId != command.UserId)
      return false;

    notification.MarkAsRead();
    await _repository.UpdateAsync(notification, ct);
    return true;
  }
}
