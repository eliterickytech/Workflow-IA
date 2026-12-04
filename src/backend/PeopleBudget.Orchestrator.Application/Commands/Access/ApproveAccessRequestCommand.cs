using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using MembershipEntity = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserProjectMembership;

namespace PeopleBudget.Orchestrator.Application.Commands.Access;

/// <summary>Aprova uma solicitacao: cria o vinculo (membership) da area para a
/// pessoa (CA-05). Pessoa nova (sem senha em nenhuma area) recebe o fluxo de
/// "definir senha"; pessoa que ja tem conta reaproveita a credencial (login +
/// switch-area). So o admin da area (area ativa) ou o Admin Global pode aprovar.</summary>
public record ApproveAccessRequestCommand(string Id) : IRequest<AccessRequestDto>;

public class ApproveAccessRequestCommandHandler
  : IRequestHandler<ApproveAccessRequestCommand, AccessRequestDto>
{
  private const int SetupTokenExpiryHours = 48;

  private readonly ICurrentUserService _currentUser;
  private readonly IAccessRequestRepository _accessRequests;
  private readonly IUserRepository _users;
  private readonly IProjectRepository _projects;
  private readonly IAccountEmailService _accountEmail;
  private readonly IEmailQueue _emailQueue;
  private readonly ILogger<ApproveAccessRequestCommandHandler> _logger;

  public ApproveAccessRequestCommandHandler(
    ICurrentUserService currentUser,
    IAccessRequestRepository accessRequests,
    IUserRepository users,
    IProjectRepository projects,
    IAccountEmailService accountEmail,
    IEmailQueue emailQueue,
    ILogger<ApproveAccessRequestCommandHandler> logger)
  {
    _currentUser = currentUser;
    _accessRequests = accessRequests;
    _users = users;
    _projects = projects;
    _accountEmail = accountEmail;
    _emailQueue = emailQueue;
    _logger = logger;
  }

  public async Task<AccessRequestDto> Handle(ApproveAccessRequestCommand command, CancellationToken ct)
  {
    AccessRequestId id;
    try { id = AccessRequestId.FromString(command.Id); }
    catch (FormatException) { throw new AccessRequestNotFoundException(command.Id); }

    var ar = await _accessRequests.GetByIdAsync(id, ct)
      ?? throw new AccessRequestNotFoundException(command.Id);

    EnsureCanDecide(ar.AreaId);

    var area = await _projects.GetByIdAsync(ar.AreaId, ct);

    var user = ar.UserId is not null ? await _users.GetByIdAsync(ar.UserId, ct) : null;
    user ??= await _users.GetByEmailAsync(ar.Email, ct);
    var isNewUser = user is null;
    user ??= UserAggregate.Create();

    string? setupToken = null;
    var existing = user.MembershipByProject(ar.AreaId);
    if (existing is null || !existing.IsActive || existing.IsPendingRelease)
    {
      if (existing is not null)
        user.RemoveMembershipByProject(ar.AreaId);

      var existingHash = user.Projects
        .Select(m => m.PasswordHash)
        .FirstOrDefault(h => !string.IsNullOrEmpty(h));

      var membership = MembershipEntity.Create(
        ar.AreaId, ar.Email, existingHash, null, ar.DisplayName,
        isPendingRelease: string.IsNullOrEmpty(existingHash));

      if (string.IsNullOrEmpty(existingHash))
      {
        setupToken = PasswordSetupToken.Generate();
        membership.Release(
          PasswordSetupToken.Hash(setupToken), DateTime.UtcNow.AddHours(SetupTokenExpiryHours));
      }

      user.AddMembership(membership);
    }

    ar.AttachUser(user.Id);
    ar.Approve(_currentUser.UserId ?? Guid.Empty);

    if (isNewUser) await _users.AddAsync(user, ct); else await _users.UpdateAsync(user, ct);
    await _accessRequests.UpdateAsync(ar, ct);

    await NotifyRequesterAsync(ar, area?.Name, setupToken, ct);

    return ar.ToDto(area?.Name);
  }

  private void EnsureCanDecide(ProjectId areaId)
  {
    if (_currentUser.IsGlobalAdmin) return;
    if (_currentUser.IsProjectAdmin && _currentUser.ActiveProjectId == areaId.Value) return;
    throw new ProjectAccessDeniedException(areaId.Value);
  }

  private async Task NotifyRequesterAsync(
    AccessRequestAggregate ar, string? areaName, string? setupToken, CancellationToken ct)
  {
    try
    {
      if (setupToken is not null)
      {
        await _accountEmail.SendAccountActivatedAsync(new AccountActivatedEmail(
          ToEmail: ar.Email,
          Name: ar.DisplayName,
          RoleLabel: "Operador (user)",
          SquadLabel: "—",
          ActivatedByLabel: _currentUser.Email ?? "Administrador",
          SetupToken: setupToken,
          ExpiryHours: SetupTokenExpiryHours), ct);
      }
      else
      {
        var label = string.IsNullOrWhiteSpace(areaName) ? "sua area" : areaName;
        await _emailQueue.EnqueueAsync(new EmailMessage(
          ar.Email,
          ar.DisplayName,
          $"Acesso aprovado — {label}",
          $"<p>Ola, {ar.DisplayName}.</p><p>Sua solicitacao de acesso a <b>{label}</b> foi aprovada. Voce ja pode acessar o portal.</p>"),
          ct);
      }
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Falha ao notificar aprovacao de acesso para {Email}.", ar.Email);
    }
  }
}
