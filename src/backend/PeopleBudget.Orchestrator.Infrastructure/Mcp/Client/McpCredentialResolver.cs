using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Client;

/// <inheritdoc cref="IMcpCredentialResolver" />
public sealed class McpCredentialResolver : IMcpCredentialResolver
{
  private readonly IUserRepository _users;
  private readonly ISecretProtector _secrets;
  private readonly IIntegrationCredentialProvider _integrations;
  private readonly ILogger<McpCredentialResolver> _logger;

  public McpCredentialResolver(
    IUserRepository users,
    ISecretProtector secrets,
    IIntegrationCredentialProvider integrations,
    ILogger<McpCredentialResolver> logger)
  {
    _users = users;
    _secrets = secrets;
    _integrations = integrations;
    _logger = logger;
  }

  public async Task<McpCredentialResolution> ResolveAsync(
    Guid userId, McpServer server, Guid? projectId = null, CancellationToken ct = default)
  {
    if (!server.RequiresUserToken)
      return McpCredentialResolution.NotRequired;

    var user = await _users.GetByIdAsync(new UserId(userId), ct);
    if (user is null)
      return Missing(server, "usuario nao encontrado");

    var memberships = Ordered(user, server.ProjectId ?? projectId);
    var reference = memberships
      .SelectMany(m => m.McpServers)
      .FirstOrDefault(r => r.McpServerId == server.Id && !string.IsNullOrEmpty(r.ApiTokenEncrypted));

    if (reference is not null)
    {
      if (reference.IsExpired(DateTime.Today))
        return new McpCredentialResolution(null,
          $"O token do MCP '{server.Name}' venceu em {reference.ExpiresAt:dd/MM/yyyy}. Renove em Configuracao pessoal > MCPs.");

      try
      {
        return new McpCredentialResolution(
          new McpCredential(_secrets.Unprotect(reference.ApiTokenEncrypted!), "mcp", reference.ExpiresAt), null);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        _logger.LogWarning("Token do MCP {Server} nao pode ser decifrado: {Error}", server.Name, ex.GetType().Name);
        return Missing(server, "o token cadastrado nao pode ser lido nesta maquina; cadastre de novo");
      }
    }

    if (server.Auth?.FallbackIntegration is { } kind)
    {
      var fallback = await _integrations.GetAsync(kind, userId, memberships.FirstOrDefault()?.ProjectId.Value, ct: ct);
      if (fallback is not null && !string.IsNullOrWhiteSpace(fallback.Secret))
        return new McpCredentialResolution(new McpCredential(fallback.Secret, $"integration:{kind}", null), null);
    }

    return Missing(server, null);
  }

  /// <summary>Vinculo do projeto informado primeiro, depois os demais ativos.</summary>
  private static List<UserProjectMembership> Ordered(User user, Guid? projectId)
    => user.Projects
      .Where(m => m.IsActive)
      .OrderByDescending(m => projectId is { } id && m.ProjectId.Value == id)
      .ToList();

  private static McpCredentialResolution Missing(McpServer server, string? detail)
  {
    var help = server.Auth?.HelpUrl is { } url ? $" Gere o token em {url}." : string.Empty;
    var reason = detail is null ? string.Empty : $" ({detail})";
    return new McpCredentialResolution(null,
      $"O MCP '{server.Name}' precisa do seu token{reason}: cadastre em Configuracao pessoal > MCPs.{help}");
  }
}
