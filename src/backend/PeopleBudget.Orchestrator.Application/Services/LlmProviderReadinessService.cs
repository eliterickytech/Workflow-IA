using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Implementacao unica da prontidao de provider (RIC-117). Combina o catalogo,
/// o token cifrado do usuario e o probe da CLI no host.
/// </summary>
public sealed class LlmProviderReadinessService : ILlmProviderReadinessService
{
  private readonly IAiProviderRepository _providers;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;
  private readonly ICliToolResolver _cliTools;
  private readonly ICliReadinessProbe _probe;
  private readonly ICliModelValidationCache _models;

  public LlmProviderReadinessService(
    IAiProviderRepository providers,
    ICurrentUserService currentUser,
    IUserRepository users,
    ICliToolResolver cliTools,
    ICliReadinessProbe probe,
    ICliModelValidationCache models)
  {
    _providers = providers;
    _currentUser = currentUser;
    _users = users;
    _cliTools = cliTools;
    _probe = probe;
    _models = models;
  }

  /// <summary>
  /// Regra de usabilidade: da pra executar se o usuario tem token de API OU se
  /// a CLI esta instalada e nao foi <b>verificada</b> como nao-autenticada.
  /// "Nao verificavel" (null) NAO bloqueia — bloquear ali produziria
  /// falso-negativo (ex.: copilot logado pelo credential store do Windows).
  /// </summary>
  public static bool IsUsable(LlmProviderReadinessDto readiness) =>
    readiness.ApiKeyReady || (readiness.CliInstalled && readiness.CliAuthenticated != false);

  /// <inheritdoc />
  public async Task<IReadOnlyList<LlmProviderReadinessDto>> ListAsync(
    Guid? projectId, CancellationToken ct = default)
  {
    var providers = await _providers.ListActiveAsync(ct);
    var scope = await _currentUser.GetProjectScopeAsync(projectId, ct);
    var scoped = providers.ApplyScope(scope).ToList();

    var user = await LoadCurrentUserAsync(ct);
    var result = new List<LlmProviderReadinessDto>(scoped.Count);

    foreach (var provider in scoped)
      result.Add(await BuildAsync(provider, user, ct));

    return result;
  }

  /// <inheritdoc />
  public async Task<LlmProviderReadinessDto?> GetAsync(
    AiProviderId providerId, CancellationToken ct = default)
  {
    var provider = await _providers.GetByIdAsync(providerId, ct);
    if (provider is null) return null;

    var user = await LoadCurrentUserAsync(ct);
    return await BuildAsync(provider, user, ct);
  }

  /// <inheritdoc />
  public async Task EnsureUsableAsync(AiProviderId providerId, CancellationToken ct = default, string? routeMode = null)
  {
    var provider = await _providers.GetByIdAsync(providerId, ct)
      ?? throw new DomainException($"Provider '{providerId.Value}' nao encontrado no catalogo.");

    var user = await LoadCurrentUserAsync(ct);
    var readiness = await BuildAsync(provider, user, ct);

    var mode = routeMode?.Trim().ToLowerInvariant();
    if (mode is not (null or "" or "auto" or "api" or "cli"))
      throw new DomainException("Rota de execucao invalida. Selecione api, cli ou auto.");

    if (mode == "api")
    {
      if (!readiness.ApiKeyReady)
        throw new DomainException($"O provider '{readiness.DisplayName}' nao tem API key para inferencia. Cadastre o token no seu perfil ou selecione CLI.");
      return;
    }

    if (mode == "cli" && (!readiness.CliInstalled || readiness.CliAuthenticated == false))
      throw new DomainException($"A CLI '{readiness.CliTool ?? readiness.Name}' nao esta instalada ou autenticada nesta maquina. Configure a CLI ou selecione API key.");

    if (!IsUsable(readiness))
    {
      var reason = readiness.CliInstalled
        ? readiness.CliDetail ?? "sessao da CLI nao autenticada."
        : $"a CLI '{readiness.CliTool ?? readiness.Name}' nao esta instalada nesta maquina.";

      throw new DomainException(
        $"O provider '{readiness.DisplayName}' nao esta pronto para executar: {reason} "
        + "Configure um token de API em Configuracao Pessoal (IA&MCP) ou autentique a CLI no host.");
    }

    if (readiness.CliInstalled && readiness.CliAuthenticated != false)
      EnsureModelAccepted(provider, readiness);
  }

  /// <summary>
  /// Segunda metade da barreira: o provider pode estar instalado e autenticado e ainda assim
  /// morrer no <c>--model</c>. Entre 11/08 e 19/08 de 2026, oito execucoes falharam com
  /// <c>Model "gpt-5-mini" from --model flag is not available</c> — o modelo estava cadastrado
  /// e era o padrao do provider, entao validar contra o catalogo nao pegaria nada. A falha
  /// aparecia como "CLI exit code 1" DEPOIS do claim, com o token da execucao ja gasto.
  ///
  /// <para>Le apenas o veredito ja conhecido (<see cref="ICliModelValidationCache.TryGet"/>):
  /// sondar aqui custaria dezenas de segundos dentro do disparo. Par ausente do cache e par
  /// "nao verificavel" NAO bloqueiam — mesma doutrina do tri-state de autenticacao.</para>
  /// </summary>
  private void EnsureModelAccepted(
    Domain.Aggregates.AiProvider.AiProvider provider, LlmProviderReadinessDto readiness)
  {
    var model = provider.DefaultModel?.Name;
    if (readiness.CliTool is not string tool || string.IsNullOrWhiteSpace(model)) return;

    var validation = _models.TryGet(tool, model);
    if (validation?.Accepted != false) return;

    throw new DomainException(
      $"O modelo '{model}' do provider '{readiness.DisplayName}' foi recusado pela CLI "
      + $"'{tool}' nesta maquina: {validation.Detail} Escolha outro modelo padrao para esse "
      + "provider em Configuracao > Provedores LLM, ou atualize a CLI para uma versao que "
      + "conheca esse modelo.");
  }

  private async Task<User?> LoadCurrentUserAsync(CancellationToken ct) =>
    _currentUser.UserId is Guid uid ? await _users.GetByIdAsync(new UserId(uid), ct) : null;

  private async Task<LlmProviderReadinessDto> BuildAsync(
    Domain.Aggregates.AiProvider.AiProvider provider, User? user, CancellationToken ct)
  {
    var apiKeyReady = user is not null
      && user.Projects
        .SelectMany(membership => membership.LlmProviders)
        .Any(reference => reference.LlmProviderId == provider.Id
          && !string.IsNullOrEmpty(reference.ApiTokenEncrypted));

    var toolName = await _cliTools.ResolveToolNameAsync(provider.Id, ct);
    var cli = toolName is null
      ? new CliReadiness(false, false, "Provider nao mapeia para nenhuma CLI conhecida.")
      : await _probe.ProbeAsync(toolName, ct);

    if (toolName == "kiro" && apiKeyReady && cli.Installed && cli.Authenticated != true)
      cli = cli with { Authenticated = null, Detail = "Chave da CLI Kiro cadastrada. Validar a autenticacao efetiva pelo teste de conexao; login local tem precedencia." };

    var result = new LlmProviderReadinessDto(
      provider.Id.Value.ToString(),
      provider.Name,
      string.IsNullOrWhiteSpace(provider.DisplayName) ? provider.Name : provider.DisplayName!,
      toolName,
      toolName != "kiro" && apiKeyReady,
      cli.Installed,
      cli.Authenticated,
      cli.Detail);
    if (toolName == "kiro")
      result = result with { ExecutionChannels = [
        new("Local", cli.Installed && cli.Authenticated != false, cli.Installed,
          cli.Authenticated == true ? "VerifiedLogin" : apiKeyReady ? "AutomationKeyUnverified" : "Unverified",
          Environment.MachineName, ["headless-v3", "resume-id", "portal-context"], cli.Detail ?? "CLI no host local."),
        new("Remote", false, false, "Unverified", null, [], "Executor remoto ainda sem configuracao e comprovacao proprias. A CLI local e sua chave nao habilitam este canal."),
        new("Api", false, false, "Unverified", null, [], "API de inferencia Kiro aguarda endpoint e contrato homologado.")
      ] };
    return result;
  }
}
