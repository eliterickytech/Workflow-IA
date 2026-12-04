using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Authorization;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, UserDto>
{
  private const int SetupTokenExpiryHours = 48;

  private readonly IUserRepository _repository;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly IProjectRepository _projectRepository;
  private readonly IAiProviderRepository _providers;
  private readonly IAuditLogService _auditLog;
  private readonly IAccountEmailService _accountEmail;
  private readonly ILogger<UpdateUserCommandHandler> _logger;

  public UpdateUserCommandHandler(
    IUserRepository repository,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository,
    IProjectRepository projectRepository,
    IAiProviderRepository providers,
    IAuditLogService auditLog,
    IAccountEmailService accountEmail,
    ILogger<UpdateUserCommandHandler> logger)
  {
    _repository = repository;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
    _projectRepository = projectRepository;
    _providers = providers;
    _auditLog = auditLog;
    _accountEmail = accountEmail;
    _logger = logger;
  }

  public async Task<UserDto> Handle(UpdateUserCommand command, CancellationToken ct)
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

    var req = command.Request;

    var membership = user.MembershipForProjectOrFirst(command.ProjectId)
      ?? throw new UserNotFoundException(command.UserId);

    membership.UpdateProfile(req.DisplayName);
    var squadMap = (await _squadRepository.ListAsync(null, ct)).ToDictionary(s => s.Id.Value);

    if (req.RoleIds != null)
      membership.SetRoles(UserIdParsing.Roles(req.RoleIds));

    if (req.SquadIds != null)
    {
      var squads = UserIdParsing.Squads(req.SquadIds).ToList();
      if (squads.Count == 0)
        throw new DomainException(
          "Toda pessoa deve pertencer a pelo menos uma squad (RIC-183). Selecione a equipe do usuario.");
      await EnsureSquadsOfMembershipProjectAsync(membership, squads, squadMap, ct);
      membership.SetSquads(squads);
    }

    if (req.LlmProviderIds != null)
      await ApplyLlmAssignmentAsync(user, membership, req, ct);

    var sendActivationEmail = false;
    string? setupToken = null;

    if (req.IsPendingRelease.HasValue && membership.IsPendingRelease && !req.IsPendingRelease.Value)
    {
      setupToken = PasswordSetupToken.Generate();
      membership.Release(
        PasswordSetupToken.Hash(setupToken), DateTime.UtcNow.AddHours(SetupTokenExpiryHours));
      sendActivationEmail = true;
    }

    if (req.IsActive.HasValue)
    {
      if (req.IsActive.Value)
      {
        membership.Activate();
      }
      else
      {
        var adminRole = await _roleRepository.GetByCodeAsync(ProfileResolver.AdministratorCode, ct);
        if (adminRole != null && membership.HasRole(adminRole.Id) && membership.IsActive)
        {
          var activeAdmins = await _repository.CountActiveByRoleIdAsync(adminRole.Id, ct);
          if (activeAdmins <= 1)
            throw new CannotDeleteLastAdminException();
        }
        membership.Deactivate();
      }
    }

    await _repository.UpdateAsync(user, ct);

    var changes = new Dictionary<string, string>();
    if (!string.IsNullOrWhiteSpace(req.DisplayName)) changes["displayName"] = req.DisplayName;
    if (req.RoleIds != null) changes["roleIds"] = string.Join(",", req.RoleIds);
    if (req.SquadIds != null) changes["squadIds"] = string.Join(",", req.SquadIds);
    if (req.IsActive.HasValue) changes["isActive"] = req.IsActive.Value.ToString().ToLowerInvariant();
    if (req.LlmProviderIds != null) changes["llmProviderIds"] = string.Join(",", req.LlmProviderIds);
    if (!string.IsNullOrWhiteSpace(req.DefaultLlmProviderId)) changes["defaultLlmProviderId"] = req.DefaultLlmProviderId!;
    if (sendActivationEmail) changes["isPendingRelease"] = "false";

    await _auditLog.RecordAsync(
      action: AuditAction.UserUpdated,
      actorUserId: NonEmpty(command.ActorUserId, "unknown"),
      actorEmail: NonEmpty(command.ActorEmail, "unknown"),
      targetUserId: user.Id.Value.ToString(),
      targetEmail: membership.Email,
      details: changes,
      ct: ct);

    var roleMap = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);

    if (sendActivationEmail && setupToken is not null)
    {
      var roleNames = membership.RoleIds
        .Where(id => roleMap.ContainsKey(id.Value)).Select(id => roleMap[id.Value].Name).ToList();
      var squadNames = membership.SquadIds
        .Where(id => squadMap.ContainsKey(id.Value)).Select(id => squadMap[id.Value].Name).ToList();

      var model = new AccountActivatedEmail(
        ToEmail: membership.Email,
        Name: membership.DisplayName,
        RoleLabel: roleNames.Count > 0 ? string.Join(", ", roleNames) : "Operador (user)",
        SquadLabel: squadNames.Count > 0 ? string.Join(", ", squadNames) : "—",
        ActivatedByLabel: NonEmpty(command.ActorEmail, "Administrador"),
        SetupToken: setupToken,
        ExpiryHours: SetupTokenExpiryHours);

      try
      {
        await _accountEmail.SendAccountActivatedAsync(model, ct);
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Falha ao enviar e-mail de ativacao para {Email}.", membership.Email);
      }
    }

    return membership.ToDto(
      user.Id.Value, membership.RoleRefs(roleMap), membership.SquadRefs(squadMap),
      defaultLlmProviderId: user.DefaultLlmProviderId?.Value.ToString());
  }

  /// <summary>Libera as LLMs escolhidas pelo admin (RIC-149): substitui o conjunto do
  /// membership por refs token-less (preservando token existente), e define a LLM default
  /// (nivel pessoa). Default e obrigatoria quando ha >=1 LLM liberada e deve estar entre
  /// elas; sem LLMs liberadas, o default e limpo.</summary>
  private async Task ApplyLlmAssignmentAsync(
    Domain.Aggregates.User.User user, UserProjectMembership membership, UpdateUserRequest req, CancellationToken ct)
  {
    var granted = req.LlmProviderIds!
      .Select(s => Guid.TryParse(s, out var g) ? (Guid?)g : null)
      .Where(g => g.HasValue)
      .Select(g => g!.Value)
      .ToHashSet();

    var existing = membership.LlmProviders
      .GroupBy(r => r.LlmProviderId.Value)
      .ToDictionary(g => g.Key, g => g.First());
    membership.SetLlmProviders(
      granted.Select(id => existing.TryGetValue(id, out var current)
        ? current
        : UserLlmProviderRef.Create(new AiProviderId(id))));

    if (granted.Count == 0)
    {
      user.SetDefaultLlmProvider(null);
      return;
    }

    if (string.IsNullOrWhiteSpace(req.DefaultLlmProviderId)
        || !Guid.TryParse(req.DefaultLlmProviderId, out var defGuid)
        || !granted.Contains(defGuid))
      throw new DomainException("Selecione a LLM default entre as LLMs liberadas para o usuario.");

    var provider = await _providers.GetByIdAsync(new AiProviderId(defGuid), ct);
    if (provider is null || !provider.IsActive)
      throw new DomainException("A LLM default precisa estar cadastrada e ativa no catalogo.");

    user.SetDefaultLlmProvider(new AiProviderId(defGuid));
  }

  /// <summary>
  /// As equipes do vinculo editado tem de ser do projeto dele (ou globais). Equipe de outro projeto
  /// e recusada, e nao movida: o vinculo carrega estado do projeto (caminhos de subprojeto,
  /// credenciais de tracker e repositorio, LLMs e MCPs) que nao vale em outro. Para levar a pessoa
  /// em outro projeto, o admin cadastra o mesmo e-mail com a equipe desse projeto, o que cria um
  /// vinculo novo e preserva o atual.
  /// </summary>
  private async Task EnsureSquadsOfMembershipProjectAsync(
    UserProjectMembership membership, IReadOnlyCollection<SquadId> squads,
    IReadOnlyDictionary<Guid, Domain.Aggregates.Squad.Squad> squadMap, CancellationToken ct)
  {
    var squadProject = UserSquadProject.Resolve(squads, squadMap, membership.SquadIds);
    if (squadProject is null || squadProject == membership.ProjectId) return;

    var target = await _projectRepository.GetByIdAsync(squadProject, ct);
    var current = await _projectRepository.GetByIdAsync(membership.ProjectId, ct);
    throw new DomainException(
      $"As equipes selecionadas sao do projeto '{target?.Name ?? squadProject.Value.ToString()}', " +
      $"mas este cadastro e do projeto '{current?.Name ?? membership.ProjectId.Value.ToString()}'. " +
      "Escolha equipes deste projeto ou cadastre o usuario com a equipe do outro projeto.");
  }

  private static string NonEmpty(string? primary, string fallback)
    => string.IsNullOrWhiteSpace(primary) ? fallback : primary;
}
