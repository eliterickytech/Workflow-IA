using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Access;

/// <summary>Recusa uma solicitacao com motivo opcional (CA-05). Registra auditoria
/// (decidedBy/decidedAt) e notifica o solicitante. So o admin da area (area ativa)
/// ou o Admin Global pode recusar.</summary>
public record RejectAccessRequestCommand(string Id, string? Reason) : IRequest<AccessRequestDto>;

public class RejectAccessRequestCommandHandler
  : IRequestHandler<RejectAccessRequestCommand, AccessRequestDto>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IAccessRequestRepository _accessRequests;
  private readonly IProjectRepository _projects;
  private readonly IEmailQueue _emailQueue;
  private readonly ILogger<RejectAccessRequestCommandHandler> _logger;

  public RejectAccessRequestCommandHandler(
    ICurrentUserService currentUser,
    IAccessRequestRepository accessRequests,
    IProjectRepository projects,
    IEmailQueue emailQueue,
    ILogger<RejectAccessRequestCommandHandler> logger)
  {
    _currentUser = currentUser;
    _accessRequests = accessRequests;
    _projects = projects;
    _emailQueue = emailQueue;
    _logger = logger;
  }

  public async Task<AccessRequestDto> Handle(RejectAccessRequestCommand command, CancellationToken ct)
  {
    AccessRequestId id;
    try { id = AccessRequestId.FromString(command.Id); }
    catch (FormatException) { throw new AccessRequestNotFoundException(command.Id); }

    var ar = await _accessRequests.GetByIdAsync(id, ct)
      ?? throw new AccessRequestNotFoundException(command.Id);

    EnsureCanDecide(ar.AreaId);

    var area = await _projects.GetByIdAsync(ar.AreaId, ct);

    ar.Reject(_currentUser.UserId ?? Guid.Empty, command.Reason);
    await _accessRequests.UpdateAsync(ar, ct);

    await NotifyRequesterAsync(ar.Email, ar.DisplayName, area?.Name, command.Reason, ct);

    return ar.ToDto(area?.Name);
  }

  private void EnsureCanDecide(ProjectId areaId)
  {
    if (_currentUser.IsGlobalAdmin) return;
    if (_currentUser.IsProjectAdmin && _currentUser.ActiveProjectId == areaId.Value) return;
    throw new ProjectAccessDeniedException(areaId.Value);
  }

  private async Task NotifyRequesterAsync(
    string email, string name, string? areaName, string? reason, CancellationToken ct)
  {
    try
    {
      var label = string.IsNullOrWhiteSpace(areaName) ? "a area solicitada" : areaName;
      var reasonHtml = string.IsNullOrWhiteSpace(reason)
        ? string.Empty
        : $"<p>Motivo: {reason}</p>";
      await _emailQueue.EnqueueAsync(new EmailMessage(
        email,
        name,
        $"Solicitacao de acesso recusada — {label}",
        $"<p>Ola, {name}.</p><p>Sua solicitacao de acesso a <b>{label}</b> foi recusada.</p>{reasonHtml}"),
        ct);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Falha ao notificar recusa de acesso para {Email}.", email);
    }
  }
}
