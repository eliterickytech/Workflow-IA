using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Executions;

public record ListExecutionsQuery(
  string? Status = null,
  string? Workflow = null,
  string? Issue = null,
  DateTime? From = null,
  DateTime? To = null,
  int Page = 1,
  int PageSize = 20,
  string? OwnerUserId = null,
  Guid? ActivityId = null,
  Guid? ProjectId = null,
  bool LatestPerActivity = false) : IRequest<PagedResult<ExecutionSummaryDto>>;

/// <summary>
/// Listagem paginada de execucoes. Alem do resumo, resolve nome e squad de quem disparou
/// cada execucao: a tabela "ao vivo" do Painel Workflow mostra as duas colunas, e a
/// execucao so guarda o id do dono.
/// </summary>
public class ListExecutionsQueryHandler
  : IRequestHandler<ListExecutionsQuery, PagedResult<ExecutionSummaryDto>>
{
  private readonly IWorkflowExecutionRepository _repository;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _userRepository;
  private readonly ISquadRepository _squadRepository;

  public ListExecutionsQueryHandler(
    IWorkflowExecutionRepository repository,
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    ISquadRepository squadRepository)
  {
    _repository = repository;
    _currentUser = currentUser;
    _userRepository = userRepository;
    _squadRepository = squadRepository;
  }

  public async Task<PagedResult<ExecutionSummaryDto>> Handle(
    ListExecutionsQuery query,
    CancellationToken ct)
  {
    EExecutionStatus? status = null;
    if (!string.IsNullOrWhiteSpace(query.Status)
        && Enum.TryParse<EExecutionStatus>(query.Status, ignoreCase: true, out var parsed))
      status = parsed;

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    var allowed = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;

    var (items, total) = await _repository.ListAsync(
      status,
      query.Workflow,
      query.Issue,
      query.From,
      query.To,
      query.Page,
      query.PageSize,
      query.OwnerUserId,
      query.ActivityId,
      allowed,
      ct,
      query.LatestPerActivity);

    var owners = await ExecutionOwnerLookup.ResolveAsync(items, _userRepository, _squadRepository, ct);

    var dtos = items
      .Select(e =>
      {
        var dto = e.ToSummaryDto();
        return owners.TryGetValue(e.Id, out var owner)
          ? dto with { OwnerName = owner.Name, OwnerSquad = owner.Squad }
          : dto;
      })
      .ToList();
    return new PagedResult<ExecutionSummaryDto>(dtos, total, query.Page, query.PageSize);
  }
}
