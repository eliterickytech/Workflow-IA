using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Application.Services.Tools;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Tools;

/// <summary>Quem invocou a tool nos ultimos <paramref name="Days"/> dias (padrao 30).</summary>
public record GetToolInvokersQuery(string Id, Guid? ProjectId = null, int Days = GetToolInvokersQueryHandler.DefaultDays)
  : IRequest<ToolInvokersDto>;

/// <summary>
/// "Quem esta invocando" a tool, para o visualizar da tela de Tools: as chamadas que o gateway MCP
/// gravou na auditoria, agrupadas por usuario. Respeita o escopo de projeto da sessao, na tool e
/// nas chamadas. Meramente informativo: a tela nao decide nada por ele.
/// </summary>
public class GetToolInvokersQueryHandler : IRequestHandler<GetToolInvokersQuery, ToolInvokersDto>
{
  public const int DefaultDays = 30;
  public const int MaxDays = 180;

  /// <summary>Teto de chamadas lidas por consulta; acima dele a resposta sai com Truncated.</summary>
  public const int MaxCalls = 5000;

  private readonly IToolRepository _tools;
  private readonly IMcpServerRepository _servers;
  private readonly IAuditLogRepository _audit;
  private readonly ICurrentUserService _currentUser;

  public GetToolInvokersQueryHandler(
    IToolRepository tools,
    IMcpServerRepository servers,
    IAuditLogRepository audit,
    ICurrentUserService currentUser)
  {
    _tools = tools;
    _servers = servers;
    _audit = audit;
    _currentUser = currentUser;
  }

  public async Task<ToolInvokersDto> Handle(GetToolInvokersQuery query, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    var tool = Guid.TryParse(query.Id, out var guid)
      ? await _tools.GetByIdAsync(new ToolId(guid), ct)
      : null;
    if (tool is null || (tool.ProjectId is Guid owner && !scope.Allows(owner)))
      throw new ToolNotFoundException($"Tool '{query.Id}' not found.");

    var days = Math.Clamp(query.Days <= 0 ? DefaultDays : query.Days, 1, MaxDays);
    var servers = (await _servers.ListAllAsync(ct)).ApplyScope(scope).ToList();
    var serverName = ToolUsageResolver.ResolveServerName(tool, servers);

    var calls = await _audit.ListByActionSinceAsync(
      McpGatewayService.AuditAction,
      DateTime.UtcNow.AddDays(-days),
      "tool",
      ToolInvocationResolver.DetailPattern(tool.Name),
      scope.AllProjects ? null : scope.ProjectIds,
      MaxCalls,
      ct);

    var invokers = ToolInvocationResolver.Summarize(calls, tool.Name, serverName);
    return new ToolInvokersDto(
      tool.Id.Value.ToString(),
      tool.Name,
      serverName,
      days,
      invokers.Sum(i => i.Calls),
      calls.Count >= MaxCalls,
      invokers);
  }
}
