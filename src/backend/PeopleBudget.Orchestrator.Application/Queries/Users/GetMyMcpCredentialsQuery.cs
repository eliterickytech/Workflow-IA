using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>
/// Configuracao pessoal &gt; MCPs: os servidores MCP que o administrador deixou ATIVOS no projeto e
/// que pedem token do usuario, cada um com a situacao da credencial da pessoa. A lista sai do
/// catalogo, entao servidor novo que pede token aparece sem mudar a tela; servidor desativado some.
/// Nunca devolve token em claro.
/// </summary>
public record GetMyMcpCredentialsQuery(string UserId, string? ProjectId = null) : IRequest<IReadOnlyList<McpCredentialDto>>;

public class GetMyMcpCredentialsQueryHandler : IRequestHandler<GetMyMcpCredentialsQuery, IReadOnlyList<McpCredentialDto>>
{
  /// <summary>Antecedencia do aviso de vencimento.</summary>
  public const int ExpiringWithinDays = 7;

  private readonly IUserRepository _users;
  private readonly IMcpServerRepository _servers;
  private readonly IIntegrationCredentialProvider _integrations;

  public GetMyMcpCredentialsQueryHandler(
    IUserRepository users, IMcpServerRepository servers, IIntegrationCredentialProvider integrations)
  {
    _users = users;
    _servers = servers;
    _integrations = integrations;
  }

  public async Task<IReadOnlyList<McpCredentialDto>> Handle(GetMyMcpCredentialsQuery query, CancellationToken ct)
  {
    if (!Guid.TryParse(query.UserId, out var userGuid))
      throw new UserNotFoundException(query.UserId);

    var user = await _users.GetByIdAsync(new UserId(userGuid), ct)
      ?? throw new UserNotFoundException(query.UserId);

    var membership = user.MembershipForProjectOrFirst(query.ProjectId)
      ?? throw new UserNotFoundException(query.UserId);

    var projectId = membership.ProjectId.Value;
    var servers = (await _servers.GetAllAsync(ct))
      .Where(s => s.IsActive && s.RequiresUserToken && (s.ProjectId is null || s.ProjectId == projectId))
      .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
      .ToList();

    var rows = new List<McpCredentialDto>(servers.Count);
    foreach (var server in servers)
    {
      var reference = membership.McpServers.FirstOrDefault(r => r.McpServerId == server.Id);
      var fallback = server.Auth?.FallbackIntegration;
      var fallbackConfigured = fallback is not null
        && await _integrations.GetAsync(fallback, userGuid, projectId, ct: ct) is { } found
        && !string.IsNullOrWhiteSpace(found.Secret);

      rows.Add(new McpCredentialDto(
        server.Id.Value.ToString(),
        server.Name,
        StatusOf(reference, fallbackConfigured, DateTime.Today),
        Configured: !string.IsNullOrEmpty(reference?.ApiTokenEncrypted),
        reference?.TokenLast4,
        reference?.ExpiresAt,
        server.Auth?.HelpUrl,
        fallback,
        fallbackConfigured));
    }

    return rows;
  }

  /// <summary>Situacao exibida na linha e usada pelo aviso de vencimento.</summary>
  public static string StatusOf(UserMcpServerRef? reference, bool fallbackConfigured, DateTime today)
  {
    if (reference is null || string.IsNullOrEmpty(reference.ApiTokenEncrypted))
      return fallbackConfigured ? "fallback" : "missing";

    if (reference.IsExpired(today))
      return "expired";

    return reference.ExpiresAt is { } at && at.Date <= today.Date.AddDays(ExpiringWithinDays)
      ? "expiring"
      : "configured";
  }
}
