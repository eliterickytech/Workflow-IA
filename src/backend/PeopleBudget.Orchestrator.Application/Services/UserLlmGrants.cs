using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <inheritdoc />
public sealed class UserLlmGrants : IUserLlmGrants
{
  private readonly IUserRepository _users;
  private readonly IAiProviderRepository _providers;
  private readonly ICurrentUserService _currentUser;

  public UserLlmGrants(
    IUserRepository users,
    IAiProviderRepository providers,
    ICurrentUserService currentUser)
  {
    _users = users;
    _providers = providers;
    _currentUser = currentUser;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<LlmGrant>> ForUserAsync(
    Guid userId, Guid? projectId, CancellationToken ct = default)
  {
    var user = await _users.GetByIdAsync(new UserId(userId), ct);
    if (user is null) return [];

    var membership = user.MembershipForProjectOrFirst(projectId?.ToString());
    if (membership is null) return [];

    var catalog = (await _providers.ListActiveAsync(ct))
      .ToDictionary(provider => provider.Id.Value, provider => provider.Name);

    return membership.LlmProviders
      .Select(reference => reference.LlmProviderId.Value)
      .Distinct()
      .Where(catalog.ContainsKey)
      .Select(id => new LlmGrant(
        new AiProviderId(id),
        catalog[id],
        CliToolCatalog.ByProviderName(catalog[id])?.ToolName))
      .ToList();
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<LlmGrant>> ForCurrentUserAsync(
    Guid? projectId, CancellationToken ct = default)
    => _currentUser.UserId is Guid userId
      ? await ForUserAsync(userId, projectId, ct)
      : [];

  /// <inheritdoc />
  public async Task<IReadOnlySet<string>> CliToolsForCurrentUserAsync(
    Guid? projectId, CancellationToken ct = default)
    => (await ForCurrentUserAsync(projectId, ct))
      .Select(grant => grant.CliTool)
      .Where(tool => !string.IsNullOrWhiteSpace(tool))
      .Select(tool => tool!)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
