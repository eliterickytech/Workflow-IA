using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public class SwitchAreaCommandHandler : IRequestHandler<SwitchAreaCommand, LoginResponse>
{
  private readonly IUserRepository _userRepository;
  private readonly IJwtTokenService _jwtTokenService;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;

  public SwitchAreaCommandHandler(
    IUserRepository userRepository,
    IJwtTokenService jwtTokenService,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository)
  {
    _userRepository = userRepository;
    _jwtTokenService = jwtTokenService;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
  }

  public async Task<LoginResponse> Handle(SwitchAreaCommand command, CancellationToken ct)
  {
    var user = await _userRepository.GetByIdAsync(new UserId(command.UserId), ct)
      ?? throw new InvalidCredentialsException();

    var membership = user.MembershipByProject(new ProjectId(command.ProjectId));
    if (membership is null || !membership.IsActive || membership.IsPendingRelease)
      throw new ProjectAccessDeniedException(command.ProjectId);

    var roleMap = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);
    var squadMap = (await _squadRepository.ListAsync(null, ct)).ToDictionary(s => s.Id.Value);

    var profile = ProfileResolver.Resolve(membership.RoleIds.Select(id =>
      roleMap.TryGetValue(id.Value, out var r) ? ProfileResolver.ProfileOf(r) : null));
    var isAdmin = profile == ERbacProfile.Administrator;
    var isGlobalAdmin = user.ComputeIsGlobalAdmin(roleMap);

    membership.RecordLogin();
    await _userRepository.UpdateAsync(user, ct);

    var token = _jwtTokenService.GenerateToken(
      user.Id.Value.ToString(),
      membership.Email,
      membership.DisplayName,
      (isAdmin || isGlobalAdmin) ? "admin" : "user",
      membership.ProjectId.Value.ToString(),
      isGlobalAdmin,
      profile is null ? null : ProfileResolver.ToCode(profile.Value));

    return new LoginResponse(
      token,
      _jwtTokenService.ExpiresInSeconds,
      membership.ToDto(user.Id.Value, membership.RoleRefs(roleMap), membership.SquadRefs(squadMap), isGlobalAdmin));
  }
}
