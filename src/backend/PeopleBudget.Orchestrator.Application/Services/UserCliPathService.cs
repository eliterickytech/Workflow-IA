using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <inheritdoc />
public sealed class UserCliPathService : IUserCliPathService
{
  private readonly IUserRepository _users;
  private readonly IAiProviderRepository _providers;

  public UserCliPathService(
    IUserRepository users,
    IAiProviderRepository providers)
  {
    _users = users;
    _providers = providers;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<ToolPathItemDto>> GetAsync(Guid userId, CancellationToken ct = default, Guid? projectId = null)
  {
    var user = await LoadAsync(userId, ct);
    var providerNameById = await LoadProviderNamesAsync(ct);

    return UserCliPaths.Compose(user, providerNameById, projectId)
      .Select(kvp => new ToolPathItemDto(kvp.Key, kvp.Value, true))
      .OrderBy(item => item.Tool, StringComparer.OrdinalIgnoreCase)
      .ToList();
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<ToolPathItemDto>> SaveAsync(
    Guid userId, IReadOnlyDictionary<string, string?> paths, CancellationToken ct = default)
  {
    var requested = Normalize(paths);
    Validate(requested);

    var user = await LoadAsync(userId, ct);
    var providers = await _providers.ListActiveAsync(ct);

    ApplyEnvironmentTools(user, requested);
    ApplyLlmTools(user, requested, providers);

    await _users.UpdateAsync(user, ct);

    var providerNameById = providers.ToDictionary(provider => provider.Id.Value, provider => provider.Name);
    var composed = UserCliPaths.Compose(user, providerNameById);

    return composed
      .Select(kvp => new ToolPathItemDto(kvp.Key, kvp.Value, true))
      .OrderBy(item => item.Tool, StringComparer.OrdinalIgnoreCase)
      .ToList();
  }

  /// <summary>Chaves em minusculo, valores aparados; valor vazio vira null (limpar).</summary>
  private static Dictionary<string, string?> Normalize(IReadOnlyDictionary<string, string?> paths)
    => (paths ?? new Dictionary<string, string?>())
      .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Key))
      .GroupBy(kvp => kvp.Key.Trim().ToLowerInvariant())
      .ToDictionary(
        group => group.Key,
        group => string.IsNullOrWhiteSpace(group.Last().Value) ? null : group.Last().Value!.Trim(),
        StringComparer.OrdinalIgnoreCase);

  /// <summary>Recusa binario fora da lista aceita para as CLIs de LLM. E aqui que a regra
  /// "so <c>copilot.cmd</c>, <c>claude.exe</c>, <c>codex.cmd</c>, <c>gemini.exe|cmd</c>"
  /// vira erro visivel em vez de um caminho silenciosamente ignorado depois.</summary>
  private static void Validate(IReadOnlyDictionary<string, string?> requested)
  {
    foreach (var (tool, path) in requested)
    {
      if (path is null || !CliToolCatalog.IsLlmTool(tool)) continue;
      if (CliToolCatalog.IsAllowedBinary(tool, path)) continue;

      throw new DomainException(
        $"Caminho invalido para a CLI '{tool}': '{path}'. "
        + $"Informe {CliToolCatalog.DescribeAllowedBinaries(tool)} — outros executaveis de mesmo "
        + "nome (como os embarcados por IDEs) nao atendem ao contrato usado pelo orquestrador.");
    }
  }

  /// <summary>Ferramentas de ambiente: substitui <c>resolvedToolPaths</c> mantendo apenas
  /// chaves nao-LLM. Uma chave ausente na requisicao preserva o valor anterior; uma chave
  /// presente com valor vazio remove.</summary>
  private static void ApplyEnvironmentTools(User user, IReadOnlyDictionary<string, string?> requested)
  {
    var next = user.ResolvedToolPaths
      .Where(kvp => !CliToolCatalog.IsLlmTool(kvp.Key))
      .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.OrdinalIgnoreCase);

    foreach (var (tool, path) in requested)
    {
      if (CliToolCatalog.IsLlmTool(tool)) continue;

      if (path is null) next.Remove(tool);
      else next[tool] = path;
    }

    user.SetResolvedToolPaths(next);
  }

  /// <summary>
  /// CLIs de LLM: grava o caminho no vinculo JA EXISTENTE do provider correspondente. Nao
  /// cria vinculo — <c>llmProviders[]</c> e a lista de LLMs LIBERADAS ao usuario (RIC-149) e
  /// so o admin (ou o proprio usuario em Configuracao pessoal) concede. Informar caminho para
  /// uma CLI nao liberada e recusado, em vez de conceder por efeito colateral.
  /// </summary>
  private static void ApplyLlmTools(
    User user, IReadOnlyDictionary<string, string?> requested, IReadOnlyList<AiProvider> providers)
  {
    foreach (var (tool, path) in requested)
    {
      if (!CliToolCatalog.IsLlmTool(tool)) continue;

      var provider = providers.FirstOrDefault(
        candidate => CliToolCatalog.ByProviderName(candidate.Name)?.ToolName == tool);

      if (provider is null)
        throw new DomainException(
          $"Nao ha provider de LLM cadastrado para a CLI '{tool}' — nao e possivel guardar o caminho.");

      var granted = false;

      foreach (var membership in user.Projects)
      {
        var providerRef = membership.LlmProviders
          .FirstOrDefault(reference => reference.LlmProviderId == provider.Id);

        if (providerRef is null) continue;

        granted = true;
        providerRef.SetResolvedPath(path);
      }

      if (!granted && path is not null)
        throw new DomainException(
          $"A LLM '{provider.DisplayName ?? provider.Name}' nao esta liberada para este usuario — "
          + "peca a liberacao ao administrador antes de informar o caminho da CLI.");
    }
  }

  private async Task<User> LoadAsync(Guid userId, CancellationToken ct)
    => await _users.GetByIdAsync(new UserId(userId), ct)
       ?? throw new DomainException($"Usuario '{userId}' nao encontrado.");

  private async Task<IReadOnlyDictionary<Guid, string>> LoadProviderNamesAsync(CancellationToken ct)
    => (await _providers.ListActiveAsync(ct))
      .ToDictionary(provider => provider.Id.Value, provider => provider.Name);
}
