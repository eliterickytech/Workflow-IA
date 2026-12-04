using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Audit;

public record ListAuditLogsQuery(
  string? Action = null,
  string? ActorUserId = null,
  string? TargetUserId = null,
  DateTime? From = null,
  DateTime? To = null,
  int Page = 1,
  int PageSize = 20,
  Guid? ProjectId = null,
  string? IssueKey = null) : IRequest<PagedResult<AuditLogDto>>;

public class ListAuditLogsQueryHandler : IRequestHandler<ListAuditLogsQuery, PagedResult<AuditLogDto>>
{
  private readonly IAuditLogRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListAuditLogsQueryHandler(IAuditLogRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<PagedResult<AuditLogDto>> Handle(ListAuditLogsQuery query, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    var allowed = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;

    var (items, total) = await _repository.ListAsync(
      query.Action,
      query.ActorUserId,
      query.TargetUserId,
      query.From,
      query.To,
      query.Page,
      query.PageSize,
      allowed,
      ct,
      originIssueKey: query.IssueKey);

    var dtos = items.Select(l => l.ToDto()).ToList();
    return new PagedResult<AuditLogDto>(dtos, total, query.Page, query.PageSize);
  }
}
