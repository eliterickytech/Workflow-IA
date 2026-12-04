using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResponse>
{
  private readonly IUserRepository _userRepository;
  private readonly IPasswordHasher _passwordHasher;
  private readonly IJwtTokenService _jwtTokenService;
  private readonly IAuditLogService _auditLog;
  private readonly IAccountLockoutService _lockoutService;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly ISecretProtector _secretProtector;
  private readonly Interfaces.Materialization.IHarnessTokenFile? _harnessTokenFile;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public LoginCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    IAuditLogService auditLog,
    IAccountLockoutService lockoutService,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository,
    ISecretProtector secretProtector,
    Interfaces.Materialization.IHarnessTokenFile? harnessTokenFile = null,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _harnessTokenFile = harnessTokenFile;
    _bootstrap = bootstrap;
    _userRepository = userRepository;
    _passwordHasher = passwordHasher;
    _jwtTokenService = jwtTokenService;
    _auditLog = auditLog;
    _lockoutService = lockoutService;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
    _secretProtector = secretProtector;
  }

  public async Task<LoginResponse> Handle(LoginCommand command, CancellationToken ct)
  {
    var normalizedEmail = command.Request.Email.ToLowerInvariant();

    var lockoutStatus = await _lockoutService.CheckAsync(normalizedEmail, ct);
    if (lockoutStatus.IsLocked && lockoutStatus.LockedUntil.HasValue)
      throw new AccountLockedException(lockoutStatus.LockedUntil.Value);

    var user = await _userRepository.GetByEmailAsync(normalizedEmail, ct);
    var membership = user?.MembershipByEmail(normalizedEmail);

    if (user is null || membership is null || string.IsNullOrEmpty(membership.PasswordHash)
        || !_passwordHasher.Verify(command.Request.Password, membership.PasswordHash)
        || !membership.IsActive || membership.IsPendingRelease)
    {
      await RecordLoginFailure(
        attemptedEmail: normalizedEmail,
        targetUserId: user?.Id.Value.ToString(),
        reason: ResolveFailureReason(membership, command.Request.Password),
        ct: ct);

      var postFailure = await _lockoutService.EvaluateAfterFailureAsync(
        normalizedEmail, user?.Id.Value.ToString(), ct);
      if (postFailure.IsLocked && postFailure.LockedUntil.HasValue)
        throw new AccountLockedException(postFailure.LockedUntil.Value);

      throw new InvalidCredentialsException();
    }

    membership.RecordLogin();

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

    var harnessRaw = _jwtTokenService.GenerateToken(
      user.Id.Value.ToString(),
      membership.Email,
      membership.DisplayName,
      (isAdmin || isGlobalAdmin) ? "admin" : "user",
      membership.ProjectId.Value.ToString(),
      isGlobalAdmin,
      profile is null ? null : ProfileResolver.ToCode(profile.Value),
      neverExpires: true);
    membership.SetApiToken(_secretProtector.Protect(harnessRaw), HarnessTokenHash.Of(harnessRaw));

    if (_harnessTokenFile is not null && membership.ApiTokenProtected is { } harnessToken)
      await _harnessTokenFile.WriteAsync(membership.ProjectId.Value, membership.Email, harnessToken, ct);

    await _userRepository.UpdateAsync(user, ct);

    if (_bootstrap is not null)
      await _bootstrap.NotifyIfOutdatedAsync(user.Id.Value, membership.ProjectId.Value, ct);

    await _auditLog.RecordAsync(
      action: AuditAction.LoginSuccess,
      actorUserId: user.Id.Value.ToString(),
      actorEmail: membership.Email,
      targetUserId: user.Id.Value.ToString(),
      targetEmail: membership.Email,
      details: null,
      ct: ct);

    return new LoginResponse(
      token,
      _jwtTokenService.ExpiresInSeconds,
      membership.ToDto(user.Id.Value, membership.RoleRefs(roleMap), membership.SquadRefs(squadMap), isGlobalAdmin));
  }

  private string ResolveFailureReason(Domain.Aggregates.User.UserProjectMembership? membership, string passwordAttempt)
  {
    if (membership is null) return "user_not_found";
    if (membership.IsPendingRelease) return "pending_release";
    if (string.IsNullOrEmpty(membership.PasswordHash)) return "no_password_hash";
    if (!membership.IsActive) return "user_inactive";
    if (!_passwordHasher.Verify(passwordAttempt, membership.PasswordHash)) return "wrong_password";
    return "unknown";
  }

  private Task RecordLoginFailure(string attemptedEmail, string? targetUserId, string reason, CancellationToken ct)
  {
    return _auditLog.RecordAsync(
      action: AuditAction.LoginFailed,
      actorUserId: "anonymous",
      actorEmail: attemptedEmail,
      targetUserId: targetUserId,
      targetEmail: attemptedEmail,
      details: new Dictionary<string, string>
      {
        ["reason"] = reason,
      },
      ct: ct);
  }
}
