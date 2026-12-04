using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Notifications;

/// <summary>
/// Marca TODAS as notificacoes ativas nao lidas do usuario (opcionalmente restritas
/// a um projeto) como lidas. Retorna quantas foram afetadas.
/// </summary>
public record MarkAllNotificationsReadCommand(Guid UserId, Guid? ProjectId = null) : IRequest<int>;

public class MarkAllNotificationsReadCommandHandler
  : IRequestHandler<MarkAllNotificationsReadCommand, int>
{
  private readonly INotificationRepository _repository;

  public MarkAllNotificationsReadCommandHandler(INotificationRepository repository)
    => _repository = repository;

  public Task<int> Handle(MarkAllNotificationsReadCommand command, CancellationToken ct)
    => _repository.MarkAllReadAsync(command.UserId, command.ProjectId, ct);
}
