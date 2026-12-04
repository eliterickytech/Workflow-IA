using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>Self-service da configuracao pessoal. NUNCA altera roles/squads (o
/// vinculo de perfil e admin-only, RIC-188). Para perfil RESTRITO, tambem nao
/// adiciona LLM nova: o restrito so configura token das LLMs ja liberadas pelo
/// administrador (RIC-149) — regra do modelo-alvo de RBAC (29/07/2026).</summary>
public class UpdateMySettingsCommandHandler : IRequestHandler<UpdateMySettingsCommand, UserSettingsDto>
{
  private readonly IUserRepository _repository;
  private readonly ISecretProtector _secretProtector;
  private readonly ICurrentUserService _currentUser;

  public UpdateMySettingsCommandHandler(
    IUserRepository repository,
    ISecretProtector secretProtector,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _secretProtector = secretProtector;
    _currentUser = currentUser;
  }

  public async Task<UserSettingsDto> Handle(UpdateMySettingsCommand command, CancellationToken ct)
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

    var req = command.Request;
    var existing = membership.Settings;

    if (req.SubProjectPaths is not null)
    {
      var paths = req.SubProjectPaths
        .Where(p => !string.IsNullOrWhiteSpace(p.Path))
        .Select(p => SubProjectPath.Create(ParseSubProjectId(p.SubProjectId), p.Path, p.IsActive, p.IsDefaultForAI))
        .ToList();
      membership.SetSubProjectPaths(paths);
    }

    if (req.LlmProviders is not null)
    {
      var restricted = _currentUser.Profile.IsRestricted();
      var byProvider = membership.LlmProviders
        .GroupBy(r => r.LlmProviderId.Value)
        .ToDictionary(g => g.Key, g => g.First());
      foreach (var item in req.LlmProviders)
      {
        if (!Guid.TryParse(item.LlmProviderId, out var pg)) continue;
        if (item.Remove)
        {
          if (user.DefaultLlmProviderId?.Value == pg)
            throw new DomainException(
              "Nao e possivel remover o provider LLM default. Defina outro default antes de remove-lo.");
          byProvider.Remove(pg);
          continue;
        }
        if (item.Ensure && !byProvider.ContainsKey(pg))
        {
          EnsureCanSelfGrant(restricted);
          byProvider[pg] = UserLlmProviderRef.Create(new AiProviderId(pg));
        }
        if (!string.IsNullOrWhiteSpace(item.ApiToken))
        {
          if (!byProvider.TryGetValue(pg, out var providerRef))
          {
            EnsureCanSelfGrant(restricted);
            providerRef = UserLlmProviderRef.Create(new AiProviderId(pg));
            byProvider[pg] = providerRef;
          }
          providerRef.SetApiToken(_secretProtector.Protect(item.ApiToken.Trim()));
        }
        if (item.PreferredChannel is not null)
        {
          var channel = item.PreferredChannel.Trim().ToLowerInvariant();
          if (channel is not ("api" or "cli"))
            throw new DomainException("Canal de geracao invalido. Selecione API key ou CLI.");
          if (!byProvider.TryGetValue(pg, out var reference))
            throw new DomainException("Habilite o provedor no seu perfil antes de escolher o canal.");
          reference.SetPreferredChannel(channel);
        }
      }
      membership.SetLlmProviders(byProvider.Values);
    }

    if (req.McpServers is not null)
    {
      var byServer = membership.McpServers.ToDictionary(r => r.McpServerId.Value, r => r);
      foreach (var item in req.McpServers)
      {
        if (!Guid.TryParse(item.McpServerId, out var sg)) continue;
        if (item.Remove) { byServer.Remove(sg); continue; }
        if (!string.IsNullOrWhiteSpace(item.ApiToken))
        {
          var token = item.ApiToken.Trim();
          byServer[sg] = UserMcpServerRef.Create(
            new McpServerId(sg), _secretProtector.Protect(token), Last4(token), item.ExpiresAt);
        }
        else if (item.SetExpiresAt && byServer.TryGetValue(sg, out var current))
        {
          current.SetExpiresAt(item.ExpiresAt);
        }
      }
      membership.SetMcpServers(byServer.Values);
    }

    var tracker = req.Tracker is not null
      ? BuildTracker(req.Tracker, existing?.Tracker, existing?.Repository)
      : existing?.Tracker;

    var repository = req.Repository is not null
      ? BuildRepository(req.Repository, existing?.Repository, tracker)
      : existing?.Repository;

    membership.UpdateSettings(MembershipSettings.Create(tracker, repository));
    await _repository.UpdateAsync(user, ct);

    return membership.ToSettingsDto(user.DefaultLlmProviderId?.Value.ToString());
  }

  /// <summary>Perfil restrito nao se auto-concede LLM (RIC-188): a liberacao e do
  /// administrador (RIC-149); aqui ele so configura token das ja liberadas.</summary>
  private static void EnsureCanSelfGrant(bool restricted)
  {
    if (restricted)
      throw new DomainException(
        "Esta LLM ainda nao foi liberada para voce. Solicite a liberacao a um administrador.");
  }

  private static SubProjectId? ParseSubProjectId(string? value)
    => Guid.TryParse(value, out var g) ? new SubProjectId(g) : null;

  /// <summary>Azure DevOps e uma integracao so, com um PAT: ao ligar o papel de rastreador sem
  /// digitar PAT, vale o do repositorio Azure DevOps ja cadastrado (e vice-versa).</summary>
  private TrackerCredentials BuildTracker(
    TrackerSettingsInput input, TrackerCredentials? existing, RepositoryCredentials? otherRole)
  {
    if (!TryParseProvider<ETrackerProvider>(input.Provider, out var provider))
      throw new DomainException($"Tracker invalido: '{input.Provider}'.");

    if (string.IsNullOrWhiteSpace(input.User))
      throw new DomainException("Usuario do tracker e obrigatorio.");

    var sharesAzure = provider == ETrackerProvider.AzureDevOps
      && otherRole?.Provider == ERepositoryProvider.AzureDevOps
      && !(existing is not null && existing.Provider == provider && !string.IsNullOrEmpty(existing.PatEncrypted));
    var (patEncrypted, patLast4) = ResolvePat(
      input.Pat,
      keepExisting: (existing is not null && existing.Provider == provider) || sharesAzure,
      existingEncrypted: sharesAzure ? otherRole!.PatEncrypted : existing?.PatEncrypted,
      existingLast4: sharesAzure ? otherRole!.PatLast4 : existing?.PatLast4,
      label: "tracker");

    return TrackerCredentials.Create(
      provider, input.User, input.Host, input.Organization, input.Project, patEncrypted, patLast4);
  }

  private RepositoryCredentials BuildRepository(
    RepositorySettingsInput input, RepositoryCredentials? existing, TrackerCredentials? otherRole)
  {
    if (!TryParseProvider<ERepositoryProvider>(input.Provider, out var provider))
      throw new DomainException($"Repositorio invalido: '{input.Provider}'.");

    if (string.IsNullOrWhiteSpace(input.User))
      throw new DomainException("Usuario do repositorio e obrigatorio.");

    var sharesAzure = provider == ERepositoryProvider.AzureDevOps
      && otherRole?.Provider == ETrackerProvider.AzureDevOps
      && !(existing is not null && existing.Provider == provider && !string.IsNullOrEmpty(existing.PatEncrypted));
    var (patEncrypted, patLast4) = ResolvePat(
      input.Pat,
      keepExisting: (existing is not null && existing.Provider == provider) || sharesAzure,
      existingEncrypted: sharesAzure ? otherRole!.PatEncrypted : existing?.PatEncrypted,
      existingLast4: sharesAzure ? otherRole!.PatLast4 : existing?.PatLast4,
      label: "repositorio");

    return RepositoryCredentials.Create(
      provider, input.User, input.Host, input.Organization, patEncrypted, patLast4);
  }

  /// <summary>Decide o PAT cifrado: se veio um novo, cifra; senao mantem o ja
  /// configurado (mesmo provider); senao e obrigatorio.</summary>
  private (string Encrypted, string? Last4) ResolvePat(
    string? incomingPat, bool keepExisting, string? existingEncrypted, string? existingLast4, string label)
  {
    if (!string.IsNullOrWhiteSpace(incomingPat))
    {
      var pat = incomingPat.Trim();
      return (_secretProtector.Protect(pat), Last4(pat));
    }

    if (keepExisting && !string.IsNullOrEmpty(existingEncrypted))
      return (existingEncrypted, existingLast4);

    throw new DomainException($"PAT do {label} e obrigatorio.");
  }

  private static bool TryParseProvider<TEnum>(string value, out TEnum result) where TEnum : struct, Enum
    => Enum.TryParse(value, ignoreCase: true, out result) && Enum.IsDefined(result);

  private static string? Last4(string pat)
    => pat.Length <= 4 ? pat : pat[^4..];
}
