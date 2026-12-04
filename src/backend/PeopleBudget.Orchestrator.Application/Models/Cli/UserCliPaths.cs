using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;

namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Compoe o mapa <c>ferramenta -&gt; caminho absoluto</c> de um usuario a partir das DUAS
/// residencias legitimas de caminho, cada uma com um dono claro:
/// <list type="bullet">
///   <item>as 4 CLIs de LLM vivem em <c>users.projects[].llmProviders[].resolvedPath</c>,
///   junto do token e do snapshot de prontidao daquele provider;</item>
///   <item>as ferramentas de ambiente (node/dotnet/git) vivem em
///   <c>users.resolvedToolPaths</c>.</item>
/// </list>
///
/// <para>O mapa e calculado a partir da leitura atual da base em cada chamada.
/// Nao e persistido nem mantido entre execucoes.</para>
/// </summary>
public static class UserCliPaths
{
  /// <summary>
  /// Monta o mapa do usuario. <paramref name="providerNameById"/> traduz o
  /// <c>llmProviderId</c> para o nome do provider no catalogo (ex.: <c>github</c>), que o
  /// <see cref="CliToolCatalog"/> converte na chave da ferramenta (<c>copilot</c>).
  /// Caminhos vazios sao ignorados; o primeiro vinculo que trouxer o provider vence.
  /// </summary>
  public static IReadOnlyDictionary<string, string> Compose(
    User user, IReadOnlyDictionary<Guid, string> providerNameById, Guid? projectId = null)
  {
    var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    foreach (var kvp in user.ResolvedToolPaths)
    {
      if (CliToolCatalog.IsLlmTool(kvp.Key)) continue;
      if (string.IsNullOrWhiteSpace(kvp.Value)) continue;
      paths[kvp.Key.Trim().ToLowerInvariant()] = kvp.Value.Trim();
    }

    foreach (var reference in user.Projects.Where(membership => projectId is null || membership.ProjectId.Value == projectId).SelectMany(membership => membership.LlmProviders))
    {
      if (string.IsNullOrWhiteSpace(reference.ResolvedPath)) continue;
      if (!providerNameById.TryGetValue(reference.LlmProviderId.Value, out var providerName)) continue;
      if (CliToolCatalog.ByProviderName(providerName) is not { } tool) continue;

      paths.TryAdd(tool.ToolName, reference.ResolvedPath.Trim());
    }

    return paths;
  }
}
