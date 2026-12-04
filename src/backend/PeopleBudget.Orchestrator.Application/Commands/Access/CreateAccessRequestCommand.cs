using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Authorization;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Application.Commands.Access;

/// <summary>Cria uma solicitacao de acesso a uma Area resolvida pelo slug. NAO cria
/// vinculo (membership) — isso so acontece na aprovacao. Anexa a solicitacao a uma
/// conta existente pelo e-mail (CA-06: pedir 2a area sem duplicar usuario).</summary>
public record CreateAccessRequestCommand(CreateAccessRequestRequest Request)
  : IRequest<AccessRequestResult>;

public class CreateAccessRequestCommandHandler
  : IRequestHandler<CreateAccessRequestCommand, AccessRequestResult>
{
  private readonly IProjectRepository _projectRepository;
  private readonly IUserRepository _userRepository;
  private readonly IAccessRequestRepository _accessRequestRepository;
  private readonly IRoleRepository _roleRepository;
  private readonly IEmailQueue _emailQueue;
  private readonly ILogger<CreateAccessRequestCommandHandler> _logger;

  public CreateAccessRequestCommandHandler(
    IProjectRepository projectRepository,
    IUserRepository userRepository,
    IAccessRequestRepository accessRequestRepository,
    IRoleRepository roleRepository,
    IEmailQueue emailQueue,
    ILogger<CreateAccessRequestCommandHandler> logger)
  {
    _projectRepository = projectRepository;
    _userRepository = userRepository;
    _accessRequestRepository = accessRequestRepository;
    _roleRepository = roleRepository;
    _emailQueue = emailQueue;
    _logger = logger;
  }

  public async Task<AccessRequestResult> Handle(CreateAccessRequestCommand command, CancellationToken ct)
  {
    var req = command.Request;
    var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
    var displayName = (req.DisplayName ?? string.Empty).Trim();
    var slug = (req.Slug ?? string.Empty).Trim().ToLowerInvariant();

    if (string.IsNullOrWhiteSpace(email))
      throw new ArgumentException("E-mail e obrigatorio.", nameof(req.Email));
    if (string.IsNullOrWhiteSpace(displayName))
      throw new ArgumentException("Nome e obrigatorio.", nameof(req.DisplayName));

    var area = await _projectRepository.GetBySlugAsync(slug, ct);
    if (area is null || !area.IsActive)
      throw new AreaNotFoundException();

    var user = await _userRepository.GetByEmailAsync(email, ct);
    if (user is not null)
    {
      var existing = user.MembershipByProject(area.Id);
      if (existing is not null && existing.IsActive && !existing.IsPendingRelease)
        throw new AlreadyAreaMemberException();
    }

    var pending = await _accessRequestRepository.GetPendingByEmailAndAreaAsync(email, area.Id, ct);
    if (pending is not null)
      throw new DuplicateAccessRequestException();

    var accessRequest = AccessRequestAggregate.Create(
      area.Id, email, displayName, user?.Id, req.Justification);

    await _accessRequestRepository.AddAsync(accessRequest, ct);

    await NotifyAreaAdminsAsync(area.Id, area.Name, email, displayName, ct);

    return new AccessRequestResult(
      accessRequest.Id.Value.ToString(),
      accessRequest.Email,
      accessRequest.DisplayName,
      accessRequest.Status.ToString());
  }

  /// <summary>Best-effort: enfileira aviso para os admins da area (role de code
  /// `administrador` com vinculo na area — por Code, RIC-187). Falha de e-mail nao
  /// derruba a solicitacao.</summary>
  private async Task NotifyAreaAdminsAsync(
    ProjectId areaId, string areaName, string requesterEmail, string requesterName, CancellationToken ct)
  {
    try
    {
      var adminRole = await _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, ct);
      if (adminRole is null) return;

      var (admins, _) = await _userRepository.ListAsync(
        areaId, adminRole.Id, isActive: true, search: null, page: 1, pageSize: 100, ct: ct);

      foreach (var admin in admins)
      {
        var membership = admin.MembershipByProject(areaId);
        if (membership is null || string.IsNullOrWhiteSpace(membership.Email)) continue;

        await _emailQueue.EnqueueAsync(new EmailMessage(
          membership.Email,
          membership.DisplayName,
          $"Nova solicitacao de acesso — {areaName}",
          $"<p>Nova solicitacao de acesso a <b>{areaName}</b> de {requesterName} ({requesterEmail}).</p>" +
          "<p>Acesse a fila de aprovacao no portal.</p>"),
          ct);
      }
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Falha ao notificar admins da area {Area}.", areaName);
    }
  }
}
