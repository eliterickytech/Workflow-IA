using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class AdminResetPasswordCommandHandler : IRequestHandler<AdminResetPasswordCommand, Unit>
{
  private readonly IUserRepository _repository;
  private readonly IPasswordHasher _passwordHasher;
  private readonly IPasswordPolicy _passwordPolicy;
  private readonly IAuditLogService _auditLog;

  public AdminResetPasswordCommandHandler(
    IUserRepository repository,
    IPasswordHasher passwordHasher,
    IPasswordPolicy passwordPolicy,
    IAuditLogService auditLog)
  {
    _repository = repository;
    _passwordHasher = passwordHasher;
    _passwordPolicy = passwordPolicy;
    _auditLog = auditLog;
  }

  public async Task<Unit> Handle(AdminResetPasswordCommand command, CancellationToken ct)
  {
    if (string.IsNullOrEmpty(command.Request.NewPassword))
      throw new WeakPasswordException("new password is required");

    UserId userId;
    try
    {
      userId = UserId.FromString(command.UserId);
    }
    catch (FormatException)
    {
      throw new UserNotFoundException(command.UserId);
    }

    var user = await _repository.GetByIdAsync(userId, ct)
      ?? throw new UserNotFoundException(command.UserId);
    var membership = user.MembershipForProjectOrFirst(command.ProjectId)
      ?? throw new UserNotFoundException(command.UserId);

    var policyResult = _passwordPolicy.Validate(command.Request.NewPassword, membership.Email);
    if (!policyResult.IsValid)
    {
      await _auditLog.RecordAsync(
        action: AuditAction.PasswordPolicyViolation,
        actorUserId: NonEmpty(command.ActorUserId, "unknown"),
        actorEmail: NonEmpty(command.ActorEmail, "unknown"),
        targetUserId: user.Id.Value.ToString(),
        targetEmail: membership.Email,
        details: new Dictionary<string, string>
        {
          ["origin"] = "admin_reset",
          ["failed_rules"] = string.Join(",", policyResult.Errors),
        },
        ct: ct);

      throw new WeakPasswordException(
        $"new password rejected: {string.Join(", ", policyResult.Errors)}");
    }

    var newHash = _passwordHasher.Hash(command.Request.NewPassword);
    membership.SetPasswordHash(newHash);
    await _repository.UpdateAsync(user, ct);

    await _auditLog.RecordAsync(
      action: AuditAction.PasswordResetByAdmin,
      actorUserId: NonEmpty(command.ActorUserId, "unknown"),
      actorEmail: NonEmpty(command.ActorEmail, "unknown"),
      targetUserId: user.Id.Value.ToString(),
      targetEmail: membership.Email,
      details: null,
      ct: ct);

    return Unit.Value;
  }

  private static string NonEmpty(string? primary, string fallback)
    => string.IsNullOrWhiteSpace(primary) ? fallback : primary;
}
