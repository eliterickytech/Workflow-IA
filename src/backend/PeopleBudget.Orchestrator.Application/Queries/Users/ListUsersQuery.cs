using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

public record ListUsersQuery(
  string? ProjectId = null,
  string? RoleId = null,
  bool? IsActive = null,
  string? Search = null,
  int Page = 1,
  int PageSize = 20) : IRequest<PagedResult<UserDto>>;

/// <summary>Lista de usuarios POR PROJETO (RIC-183). O escopo vem do
/// <see cref="ProjectScope"/> derivado no servidor (memberships/claims, padrao
/// RIC-87), nunca so do query param: Administrador Global ve todos os projetos (com
/// narrowing opcional via <c>ProjectId</c>); os demais ficam limitados aos proprios
/// projetos. Os mapas de roles/squads dos chips seguem o MESMO escopo, para nao
/// vazar nomes de catalogos de outros projetos.</summary>
public class ListUsersQueryHandler : IRequestHandler<ListUsersQuery, PagedResult<UserDto>>
{
  private readonly IUserRepository _repository;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly ICurrentUserService _currentUser;

  public ListUsersQueryHandler(
    IUserRepository repository,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
    _currentUser = currentUser;
  }

  public async Task<PagedResult<UserDto>> Handle(ListUsersQuery query, CancellationToken ct)
  {
    Guid? requested = null;
    if (!string.IsNullOrWhiteSpace(query.ProjectId) && Guid.TryParse(query.ProjectId, out var pg))
      requested = pg;

    RoleId? roleId = null;
    if (!string.IsNullOrWhiteSpace(query.RoleId) && Guid.TryParse(query.RoleId, out var rg))
      roleId = new RoleId(rg);

    var scope = await _currentUser.GetProjectScopeAsync(requested, ct);
    var allowed = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;

    var (items, total) = await _repository.ListAsync(
      null, roleId, query.IsActive, query.Search, query.Page, query.PageSize, allowed, ct);

    var roleMap = (await _roleRepository.ListAsync(null, ct)).ApplyScope(scope).ToDictionary(r => r.Id.Value);
    var squadMap = (await _squadRepository.ListAsync(null, ct))
      .Where(s => scope.AllProjects || s.ProjectId == null || scope.Allows(s.ProjectId.Value))
      .ToDictionary(s => s.Id.Value);

    var dtos = items
      .Select(u =>
      {
        var m = allowed is null
          ? u.Projects.FirstOrDefault()
          : u.Projects.FirstOrDefault(p => allowed.Contains(p.ProjectId.Value));
        return m is null ? null : m.ToDto(
          u.Id.Value, m.RoleRefs(roleMap), m.SquadRefs(squadMap),
          defaultLlmProviderId: u.DefaultLlmProviderId?.Value.ToString());
      })
      .Where(d => d is not null)
      .Select(d => d!)
      .ToList();

    return new PagedResult<UserDto>(dtos, total, query.Page, query.PageSize);
  }
}
