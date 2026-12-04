using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Role;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Queries.Roles;

namespace PeopleBudget.Orchestrator.Application.Commands.Roles;

public class RoleHandlers :
  IRequestHandler<ListRolesQuery, IReadOnlyList<RoleDto>>,
  IRequestHandler<GetRoleByIdQuery, RoleDto>,
  IRequestHandler<CreateRoleCommand, RoleDto>,
  IRequestHandler<UpdateRoleCommand, RoleDto>,
  IRequestHandler<DeleteRoleCommand, Unit>
{
  private readonly IRoleRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public RoleHandlers(IRoleRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<RoleDto>> Handle(ListRolesQuery q, CancellationToken ct)
  {
    var list = await _repository.ListAsync(q.IsActive, ct);
    var scope = await _currentUser.GetProjectScopeAsync(q.ProjectId, ct);
    return list.ApplyScope(scope).Select(ToDto).ToList();
  }

  public async Task<RoleDto> Handle(GetRoleByIdQuery q, CancellationToken ct)
  {
    var r = await _repository.GetByIdAsync(RoleId.FromString(q.Id), ct)
            ?? throw new DomainException($"Funcao '{q.Id}' nao encontrada.");
    return ToDto(r);
  }

  public async Task<RoleDto> Handle(CreateRoleCommand cmd, CancellationToken ct)
  {
    var name = (cmd.Request.Name ?? string.Empty).Trim();
    var existing = await _repository.GetByNameAsync(name, ct);
    if (existing != null)
      throw new DomainException($"Ja existe uma funcao com o nome '{name}'.");

    var role = Role.Create(cmd.Request.Name, cmd.Request.Description, cmd.Request.Color, cmd.Request.Icon, cmd.ActorUserId);
    role.SetProfile(ParseProfile(cmd.Request.Profile), cmd.ActorUserId);
    await _repository.AddAsync(role, ct);
    return ToDto(role);
  }

  public async Task<RoleDto> Handle(UpdateRoleCommand cmd, CancellationToken ct)
  {
    var r = await _repository.GetByIdAsync(RoleId.FromString(cmd.Id), ct)
            ?? throw new DomainException($"Funcao '{cmd.Id}' nao encontrada.");
    r.Update(cmd.Request.Name ?? r.Name, cmd.Request.Description, cmd.Request.Color, cmd.Request.Icon, cmd.ActorUserId);
    r.SetProfile(ParseProfile(cmd.Request.Profile), cmd.ActorUserId);
    if (cmd.Request.IsActive.HasValue)
    {
      if (cmd.Request.IsActive.Value) r.Activate(cmd.ActorUserId);
      else r.Deactivate(cmd.ActorUserId);
    }
    await _repository.UpdateAsync(r, ct);
    return ToDto(r);
  }

  public async Task<Unit> Handle(DeleteRoleCommand cmd, CancellationToken ct)
  {
    var r = await _repository.GetByIdAsync(RoleId.FromString(cmd.Id), ct)
            ?? throw new DomainException($"Funcao '{cmd.Id}' nao encontrada.");
    r.Deactivate(cmd.ActorUserId);
    await _repository.UpdateAsync(r, ct);
    return Unit.Value;
  }

  /// <summary>Traduz o code do perfil vindo da tela Funcoes (RIC-107). Vazio/null =
  /// sem perfil (default-deny); code desconhecido e erro de dominio, nao silencioso.</summary>
  private static Domain.Enums.ERbacProfile? ParseProfile(string? code)
  {
    if (string.IsNullOrWhiteSpace(code)) return null;
    return Authorization.ProfileResolver.FromCode(code)
      ?? throw new DomainException($"Perfil de acesso desconhecido: '{code}'.");
  }

  /// <summary>O DTO expoe o perfil EFETIVO (campo associado com fallback no code,
  /// <c>ProfileResolver.ProfileOf</c>): e o que os usuarios da funcao realmente
  /// enxergam — roles do seed aparecem com o perfil mesmo antes do backfill M172.</summary>
  private static RoleDto ToDto(Role r) => new(
    r.Id.Value.ToString(), r.Name, r.Code, r.Description, r.Color, r.Icon, r.IsActive, r.CreatedAt, r.UpdatedAt,
    Authorization.ProfileResolver.ProfileOf(r) is { } p ? Authorization.ProfileResolver.ToCode(p) : null);
}
