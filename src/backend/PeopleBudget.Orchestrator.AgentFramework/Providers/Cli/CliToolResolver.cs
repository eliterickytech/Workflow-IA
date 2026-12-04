using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;

/// <summary>
/// Implementacao de <see cref="ICliToolResolver"/>: busca o provider por Id na
/// colecao de providers e mapeia o nome dele para a ferramenta de CLI, usando os
/// aliases do <see cref="CliToolCatalog"/> (anthropic-&gt;claude,
/// openai-&gt;codex, google-&gt;gemini, github-&gt;copilot).
/// </summary>
public sealed class CliToolResolver : ICliToolResolver
{
  private readonly IAiProviderRepository _providers;

  public CliToolResolver(IAiProviderRepository providers)
  {
    _providers = providers;
  }

  /// <inheritdoc />
  public async Task<string?> ResolveToolNameAsync(
    AiProviderId providerId, CancellationToken ct = default)
  {
    var provider = await _providers.GetByIdAsync(providerId, ct);
    return CliToolCatalog.ByProviderName(provider?.Name)?.ToolName;
  }
}
