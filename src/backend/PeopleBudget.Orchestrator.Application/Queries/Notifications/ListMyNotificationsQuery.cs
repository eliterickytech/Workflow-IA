using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Notifications;

/// <summary>
/// Lista as notificacoes ativas do usuario autenticado (opcionalmente restritas a
/// um projeto e/ou apenas as nao lidas) + o total de nao lidas para o badge do sino.
/// </summary>
public record ListMyNotificationsQuery(
  Guid UserId,
  Guid? ProjectId = null,
  bool UnreadOnly = false,
  int Page = 1,
  int PageSize = 20) : IRequest<NotificationsSummaryDto>;

public class ListMyNotificationsQueryHandler
  : IRequestHandler<ListMyNotificationsQuery, NotificationsSummaryDto>
{
  private readonly INotificationRepository _repository;

  public ListMyNotificationsQueryHandler(INotificationRepository repository)
    => _repository = repository;

  public async Task<NotificationsSummaryDto> Handle(ListMyNotificationsQuery query, CancellationToken ct)
  {
    var (items, total) = await _repository.ListByUserAsync(
      query.UserId, query.ProjectId, query.UnreadOnly, query.Page, query.PageSize, ct);

    var unread = await _repository.CountUnreadAsync(query.UserId, query.ProjectId, ct);

    return new NotificationsSummaryDto(
      items.Select(n => n.ToDto()).ToList(),
      total,
      unread,
      query.Page,
      query.PageSize);
  }
}
