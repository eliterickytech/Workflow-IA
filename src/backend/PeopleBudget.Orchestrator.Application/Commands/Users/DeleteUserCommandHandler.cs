using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Authorization;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class DeleteUserCommandHandler : IRequestHandler<DeleteUserCommand, Unit>
{
  private readonly IUserRepository _repository;
  private readonly IRoleRepository _roleRepository;
  private readonly IAuditLogService _auditLog;

  public DeleteUserCommandHandler(
    IUserRepository repository,
    IRoleRepository roleRepository,
    IAuditLogService auditLog)
  {
    _repository = repository;
    _roleRepository = roleRepository;
    _auditLog = auditLog;
  }

  public async Task<Unit> Handle(DeleteUserCommand command, CancellationToken ct)
  {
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

    var adminRole = await _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, ct);
    if (adminRole != null && membership.HasRole(adminRole.Id) && membership.IsActive)
    {
      var activeAdmins = await _repository.CountActiveByRoleIdAsync(adminRole.Id, ct);
      if (activeAdmins <= 1)
        throw new CannotDeleteLastAdminException();
    }

    if (user.MembershipCount > 1 && user.RemoveMembershipByProject(membership.ProjectId))
      await _repository.UpdateAsync(user, ct);
    else
      await _repository.DeleteAsync(userId, ct);

    await _auditLog.RecordAsync(
      action: AuditAction.UserDeleted,
      actorUserId: NonEmpty(command.ActorUserId, "unknown"),
      actorEmail: NonEmpty(command.ActorEmail, "unknown"),
      targetUserId: user.Id.Value.ToString(),
      targetEmail: membership.Email,
      details: new Dictionary<string, string>
      {
        ["target_roleIds"] = string.Join(",", membership.RoleIds.Select(r => r.Value.ToString())),
        ["target_was_active"] = membership.IsActive.ToString().ToLowerInvariant(),
      },
      ct: ct);

    return Unit.Value;
  }

  private static string NonEmpty(string? primary, string fallback)
    => string.IsNullOrWhiteSpace(primary) ? fallback : primary;
}
