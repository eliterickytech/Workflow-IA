using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, Unit>
{
  private readonly IUserRepository _repository;
  private readonly IPasswordHasher _passwordHasher;
  private readonly IPasswordPolicy _passwordPolicy;
  private readonly IAuditLogService _auditLog;

  public ChangePasswordCommandHandler(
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

  public async Task<Unit> Handle(ChangePasswordCommand command, CancellationToken ct)
  {
    var req = command.Request;
    if (string.IsNullOrEmpty(req.CurrentPassword) || string.IsNullOrEmpty(req.NewPassword))
      throw new InvalidCredentialsException();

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

    if (string.IsNullOrEmpty(membership.PasswordHash))
      throw new InvalidCredentialsException();

    if (!_passwordHasher.Verify(req.CurrentPassword, membership.PasswordHash))
      throw new InvalidCredentialsException();

    if (req.NewPassword == req.CurrentPassword)
    {
      await RecordPolicyViolation(command, user, membership.Email, new[] { "same_as_current" }, ct);
      throw new WeakPasswordException("new password must be different from current");
    }

    var policyResult = _passwordPolicy.Validate(req.NewPassword, membership.Email);
    if (!policyResult.IsValid)
    {
      await RecordPolicyViolation(command, user, membership.Email, policyResult.Errors, ct);
      throw new WeakPasswordException(
        $"new password rejected: {string.Join(", ", policyResult.Errors)}");
    }

    var newHash = _passwordHasher.Hash(req.NewPassword);
    membership.SetPasswordHash(newHash);

    membership.SetApiToken(null);

    await _repository.UpdateAsync(user, ct);

    await _auditLog.RecordAsync(
      action: AuditAction.PasswordChanged,
      actorUserId: NonEmpty(command.ActorUserId, user.Id.Value.ToString()),
      actorEmail: NonEmpty(command.ActorEmail, membership.Email),
      targetUserId: user.Id.Value.ToString(),
      targetEmail: membership.Email,
      details: null,
      ct: ct);

    return Unit.Value;
  }

  private Task RecordPolicyViolation(
    ChangePasswordCommand command,
    Domain.Aggregates.User.User user,
    string email,
    IReadOnlyList<string> errors,
    CancellationToken ct)
  {
    return _auditLog.RecordAsync(
      action: AuditAction.PasswordPolicyViolation,
      actorUserId: NonEmpty(command.ActorUserId, user.Id.Value.ToString()),
      actorEmail: NonEmpty(command.ActorEmail, email),
      targetUserId: user.Id.Value.ToString(),
      targetEmail: email,
      details: new Dictionary<string, string>
      {
        ["origin"] = "change_password",
        ["failed_rules"] = string.Join(",", errors),
      },
      ct: ct);
  }

  private static string NonEmpty(string? primary, string fallback)
    => string.IsNullOrWhiteSpace(primary) ? fallback : primary;
}
