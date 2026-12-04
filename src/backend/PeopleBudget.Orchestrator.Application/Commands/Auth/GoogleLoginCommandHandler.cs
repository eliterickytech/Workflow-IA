using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public class GoogleLoginCommandHandler : IRequestHandler<GoogleLoginCommand, LoginResponse>
{
  private readonly IUserRepository _userRepository;
  private readonly IGoogleTokenValidator _googleValidator;
  private readonly IJwtTokenService _jwtTokenService;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly HarnessTokenIssuer _harnessTokenIssuer;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public GoogleLoginCommandHandler(
    IUserRepository userRepository,
    IGoogleTokenValidator googleValidator,
    IJwtTokenService jwtTokenService,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository,
    HarnessTokenIssuer harnessTokenIssuer,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _bootstrap = bootstrap;
    _userRepository = userRepository;
    _googleValidator = googleValidator;
    _jwtTokenService = jwtTokenService;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
    _harnessTokenIssuer = harnessTokenIssuer;
  }

  public async Task<LoginResponse> Handle(GoogleLoginCommand command, CancellationToken ct)
  {
    var googleUser = await _googleValidator.ValidateAsync(command.Request.IdToken, ct)
      ?? throw new InvalidCredentialsException();

    var normalizedEmail = googleUser.Email.ToLowerInvariant();
    var user = await _userRepository.GetByGoogleIdAsync(googleUser.GoogleId, ct);
    var membership = user?.MembershipByGoogleId(googleUser.GoogleId);

    if (user is null || membership is null)
    {
      user = await _userRepository.GetByEmailAsync(normalizedEmail, ct);
      membership = user?.MembershipByEmail(normalizedEmail);
      if (user is null || membership is null)
      {
        throw new AccountPendingActivationException(normalizedEmail);
      }
      membership.LinkGoogle(googleUser.GoogleId);
    }

    if (!membership.IsActive)
    {
      await _userRepository.UpdateAsync(user, ct);
      throw new AccountPendingActivationException(membership.Email);
    }

    membership.RecordLogin();
    await _harnessTokenIssuer.IssueAsync(user, membership, ct);
    await _userRepository.UpdateAsync(user, ct);

    if (_bootstrap is not null)
      await _bootstrap.NotifyIfOutdatedAsync(user.Id.Value, membership.ProjectId.Value, ct);

    var roleMap = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);
    var squadMap = (await _squadRepository.ListAsync(null, ct)).ToDictionary(s => s.Id.Value);
    var profile = ProfileResolver.Resolve(membership.RoleIds.Select(id =>
      roleMap.TryGetValue(id.Value, out var r) ? ProfileResolver.ProfileOf(r) : null));
    var isAdmin = profile == ERbacProfile.Administrator;
    var isGlobalAdmin = user.ComputeIsGlobalAdmin(roleMap);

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

