using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Implementacao do preflight do desktop (RIC-139). Fase 0 le a base runtime do
/// catalogo `prerequisites` e detecta via shell. Fase 1 reusa
/// <see cref="ILlmProviderReadinessService"/> (catalogo + token + probe) e adiciona
/// o veredito FUNCIONAL: status para claude/codex (ja no tri-state do probe) e smoke
/// test para copilot/gemini (nao verificaveis por status).
/// </summary>
public sealed class PreflightService : IPreflightService
{
  private static readonly TimeSpan DetectTimeout = TimeSpan.FromSeconds(8);
  private const string DefaultSmokePrompt = "responda apenas OK";

  private readonly IPrerequisiteRepository _prerequisites;
  private readonly IShellCommandRunner _shell;
  private readonly ILlmProviderReadinessService _readiness;
  private readonly ICliSmokeTester _smoke;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;

  public PreflightService(
    IPrerequisiteRepository prerequisites,
    IShellCommandRunner shell,
    ILlmProviderReadinessService readiness,
    ICliSmokeTester smoke,
    ICurrentUserService currentUser,
    IUserRepository users)
  {
    _prerequisites = prerequisites;
    _shell = shell;
    _readiness = readiness;
    _smoke = smoke;
    _currentUser = currentUser;
    _users = users;
  }

  public async Task<BasePreflightDto> GetBaseStatusAsync(CancellationToken ct = default)
  {
    var items = await _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Runtime, ct);
    var results = new List<PreflightItemDto>(items.Count);

    foreach (var item in items)
    {
      var (present, detail) = await DetectAsync(item, ct);
      results.Add(new PreflightItemDto(
        item.Key,
        item.Kind.ToString(),
        present,
        detail,
        Installable: !string.IsNullOrWhiteSpace(item.InstallCommand)));
    }

    return new BasePreflightDto(results);
  }

  public async Task<UserPreflightDto> GetUserReadinessAsync(Guid? projectId, CancellationToken ct = default)
  {
    var readiness = await _readiness.ListAsync(projectId, ct);

    var user = _currentUser.UserId is Guid uid
      ? await _users.GetByIdAsync(new UserId(uid), ct)
      : null;

    var defaultProviderId = user?.DefaultLlmProviderId?.Value;
    var registered = user is null
      ? new HashSet<Guid>()
      : user.Projects
        .SelectMany(membership => membership.LlmProviders)
        .Select(reference => reference.LlmProviderId.Value)
        .ToHashSet();

    var cliByTool = (await _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, ct))
      .Where(item => !string.IsNullOrWhiteSpace(item.CliTool))
      .GroupBy(item => item.CliTool!, StringComparer.OrdinalIgnoreCase)
      .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

    var providers = new List<ProviderPreflightDto>(readiness.Count);
    foreach (var item in readiness)
    {
      var providerGuid = Guid.TryParse(item.ProviderId, out var pg) ? pg : Guid.Empty;
      var isDefault = defaultProviderId == providerGuid && providerGuid != Guid.Empty;
      var prereq = item.CliTool is not null && cliByTool.TryGetValue(item.CliTool, out var found)
        ? found
        : null;

      var functional = await ResolveFunctionalAsync(item, prereq, runSmoke: isDefault, ct);

      providers.Add(new ProviderPreflightDto(
        item.ProviderId,
        item.Name,
        item.DisplayName,
        item.CliTool,
        IsDefault: isDefault,
        IsRegistered: registered.Contains(providerGuid),
        item.CliInstalled,
        item.CliAuthenticated,
        functional,
        item.CliDetail,
        prereq?.Key));
    }

    var ordered = providers
      .OrderByDescending(provider => provider.IsDefault)
      .ThenByDescending(provider => provider.IsRegistered)
      .ThenBy(provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase)
      .ToList();

    return new UserPreflightDto(ordered, defaultProviderId?.ToString());
  }

  /// <summary>Veredito funcional de um provider: exige CLI instalada; status verificado
  /// decide direto; "nao verificavel" (null) so cai no smoke test quando
  /// <paramref name="runSmoke"/> — reservado ao provider DEFAULT, o unico que gateia a
  /// subida — para nao gastar uma chamada real de LLM por provider a cada preflight.
  /// Providers nao-default "nao verificaveis" ficam como desconhecido (null).</summary>
  private async Task<bool?> ResolveFunctionalAsync(
    LlmProviderReadinessDto item, Prerequisite? prereq, bool runSmoke, CancellationToken ct)
  {
    if (!item.CliInstalled || item.CliTool is null)
      return false;

    if (item.CliAuthenticated == true)
      return true;

    if (item.CliAuthenticated == false)
      return false;

    if (!runSmoke)
      return null;

    var prompt = prereq?.SmokePrompt ?? DefaultSmokePrompt;
    return await _smoke.SmokeAsync(item.CliTool, prompt, ct);
  }

  /// <summary>Gate pos-login (RIC-157). NAO roda smoke test: le o SNAPSHOT ja gravado em
  /// users.projects[].llmProviders[] — o provider LLM DEFAULT do usuario precisa estar com a
  /// CLI instalada E autenticada (UserLlmProviderRef.CliReady). O smoke/probe vive na tela de
  /// Provedores (GetUserReadinessAsync), nao aqui. Manter isto barato (leitura de banco) e o
  /// que permite futuramente impor o gate no backend a cada request.</summary>
  public async Task<PreflightGateDto> GetGateAsync(Guid? projectId, CancellationToken ct = default)
  {
    var user = _currentUser.UserId is Guid uid
      ? await _users.GetByIdAsync(new UserId(uid), ct)
      : null;

    var needsPathDiscovery = user is null
      || (user.ResolvedToolPaths.Count == 0
          && !user.Projects
            .SelectMany(membership => membership.LlmProviders)
            .Any(reference => !string.IsNullOrWhiteSpace(reference.ResolvedPath)));

    var ready = false;
    if (user?.DefaultLlmProviderId is { } defaultId)
    {
      var membership = user.MembershipForProjectOrFirst(projectId?.ToString());
      ready = membership?.LlmProviders
        .FirstOrDefault(reference => reference.LlmProviderId.Value == defaultId.Value)?.CliReady == true;
    }

    var exempt = _currentUser.IsProjectAdmin || _currentUser.IsGlobalAdmin;
    var locked = !exempt && !ready;

    return new PreflightGateDto(needsPathDiscovery, ready, exempt, locked);
  }

  private async Task<(bool Present, string? Detail)> DetectAsync(Prerequisite item, CancellationToken ct)
  {
    try
    {
      var result = await _shell.RunAsync(item.DetectCommand, DetectTimeout, ct);
      var present = Regex.IsMatch(result.Combined, item.DetectMatch, RegexOptions.Multiline);
      var detail = present
        ? FirstLine(result.Combined)
        : $"'{item.DetectCommand}' nao satisfez o esperado.";
      return (present, detail);
    }
    catch (Exception ex)
    {
      return (false, $"Falha ao detectar '{item.Key}': {ex.Message}");
    }
  }

  private static string? FirstLine(string text)
  {
    if (string.IsNullOrWhiteSpace(text)) return null;
    var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
    return line?.Trim();
  }
}
