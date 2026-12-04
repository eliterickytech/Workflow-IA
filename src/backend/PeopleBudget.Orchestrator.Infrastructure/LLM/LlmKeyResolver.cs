using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.LLM;

public class LlmKeyResolver : ILlmKeyResolver
{
  private readonly IAiProviderRepository _providerRepo;
  private readonly ISecretProtector _secretProtector;
  private readonly ILogger<LlmKeyResolver> _logger;

  public LlmKeyResolver(
    IAiProviderRepository providerRepo,
    ISecretProtector secretProtector,
    ILogger<LlmKeyResolver> logger)
  {
    _providerRepo = providerRepo;
    _secretProtector = secretProtector;
    _logger = logger;
  }

  /// <summary>
  /// Ultimo recurso quando nem o agente escolheu modelo nem o provider tem um padrao
  /// habilitado no catalogo (RIC-215). Antes esta constante era a UNICA fonte: o
  /// catalogo de modelos existia no banco e nao era consultado.
  /// </summary>
  private const string FallbackModelName = "gpt-4o-mini";

  public async Task<ResolvedLlmConfig> ResolveAsync(
    Agent agent, User? user, AiProviderId? providerOverrideId = null, CancellationToken ct = default)
  {
    var effectiveProviderId = providerOverrideId ?? agent.LlmProviderId
      ?? (Guid.TryParse(agent.LlmConfiguration?.LlmProviderId, out var configured) ? new AiProviderId(configured) : null)
      ?? user?.DefaultLlmProviderId;
    string? providerName = null;
    string? providerDefaultModel = null;
    Domain.Aggregates.AiProvider.AiProvider? assignedProvider = null;
    if (effectiveProviderId is not null)
    {
      assignedProvider = await _providerRepo.GetByIdAsync(effectiveProviderId, ct);
      providerName = assignedProvider?.Name;
      providerDefaultModel = assignedProvider?.DefaultModel?.Name;
    }

    var agentModel = providerOverrideId is null || providerOverrideId == agent.LlmProviderId
      ? agent.LlmConfiguration?.ModelName : null;
    string ResolveModelName() => agentModel ?? providerDefaultModel ?? FallbackModelName;

    /// <summary>
    /// Diz se o modelo foi ESCOLHIDO (agente ou catalogo do provider) ou se caiu no fallback
    /// generico. Quem consome a rota CLI so pode repassar <c>--model</c> na primeira hipotese:
    /// o fallback e um modelo de API e a ferramenta recusa o que nao conhece (RIC-227).
    /// </summary>
    bool ModelWasChosen() =>
      agentModel is not null || providerDefaultModel is not null;

    if (providerOverrideId is null && agent.LlmConfiguration is { ApiKey: not null } agentConfig)
    {
      _logger.LogInformation(
        "LLM key resolved via Tier 1 (Agent) for agent '{AgentName}'", agent.Name);

      var modelName = agentConfig.ModelName ?? providerDefaultModel ?? FallbackModelName;
      string? baseUrl = null;

      if (!string.IsNullOrEmpty(agentConfig.LlmProviderId))
      {
        var provider = await _providerRepo.GetByIdAsync(
          AiProviderId.FromString(agentConfig.LlmProviderId), ct);
        baseUrl = provider?.BaseUrl;
      }

      return new ResolvedLlmConfig(
        agentConfig.ApiKey, modelName, baseUrl, "Agent", providerName,
        ModelIsExplicit: agentConfig.ModelName is not null || providerDefaultModel is not null);
    }

    var targetProviderId = effectiveProviderId?.Value.ToString();

    if (user is not null && !string.IsNullOrWhiteSpace(targetProviderId)
        && Guid.TryParse(targetProviderId, out var pg))
    {
      var pid = new AiProviderId(pg);
      var refWithKey = user.Projects
        .SelectMany(m => m.LlmProviders)
        .FirstOrDefault(r => r.LlmProviderId == pid && !string.IsNullOrEmpty(r.ApiTokenEncrypted));

      if (refWithKey is not null)
      {
        var apiKey = TryUnprotect(refWithKey.ApiTokenEncrypted!, agent.Name);
        if (!string.IsNullOrEmpty(apiKey))
        {
          var provider = assignedProvider ?? await _providerRepo.GetByIdAsync(pid, ct);
          _logger.LogInformation(
            "LLM key resolved via Tier 2 (user apiToken) for agent '{AgentName}'", agent.Name);
          return new ResolvedLlmConfig(
            apiKey,
            ResolveModelName(),
            provider?.BaseUrl,
            "UserToken",
            providerName ?? provider?.Name,
            ModelIsExplicit: ModelWasChosen());
        }
      }
    }

    _logger.LogInformation(
      "LLM key NAO resolvida para agent '{AgentName}'. Retornando config vazia — "
      + "ok pra backends CLI; backends de API direta vao falhar no Create() do client.",
      agent.Name);

    return new ResolvedLlmConfig(
      ApiKey: string.Empty,
      ModelName: ResolveModelName(),
      ProviderBaseUrl: null,
      ResolutionTier: "None",
      ProviderName: providerName,
      ModelIsExplicit: ModelWasChosen());
  }

  private string TryUnprotect(string ciphertext, string agentName)
  {
    try { return _secretProtector.Unprotect(ciphertext); }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Falha ao decifrar apiToken LLM do usuario para agent '{AgentName}'.", agentName);
      return string.Empty;
    }
  }
}
