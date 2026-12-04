using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Audit;

/// <summary>
/// KPIs da trilha de auditoria (eventos hoje, falhas, acessos negados, acoes
/// sensiveis, total) sobre o mesmo filtro/escopo do list. Alimenta os cards da
/// tela Audit Logs sem depender da janela carregada no cliente.
/// </summary>
public record GetAuditSummaryQuery(
  string? Action = null,
  string? ActorUserId = null,
  string? TargetUserId = null,
  DateTime? From = null,
  DateTime? To = null,
  Guid? ProjectId = null) : IRequest<AuditSummaryDto>;

public class GetAuditSummaryQueryHandler : IRequestHandler<GetAuditSummaryQuery, AuditSummaryDto>
{
  private readonly IAuditLogRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetAuditSummaryQueryHandler(IAuditLogRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AuditSummaryDto> Handle(GetAuditSummaryQuery query, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    var allowed = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;

    var counts = await _repository.SummaryAsync(
      query.Action,
      query.ActorUserId,
      query.TargetUserId,
      query.From,
      query.To,
      allowed,
      DateTime.UtcNow.Date,
      ct);

    return new AuditSummaryDto(counts.Today, counts.Failures, counts.Denied, counts.Sensitive, counts.Total);
  }
}
