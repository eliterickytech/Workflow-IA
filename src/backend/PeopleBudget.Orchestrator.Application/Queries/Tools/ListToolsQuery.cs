using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Application.Services.Tools;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Application.Queries.Tools;

public record ListToolsQuery(Guid? ProjectId = null) : IRequest<IReadOnlyList<ToolDto>>;

/// <summary>
/// Catalogo de tools do escopo da sessao, cada uma com o servidor MCP que a serve (o grupo da
/// tela) e quem a usa (agentes, skills e workflows do mesmo escopo). O uso sai do cadastro, nao de
/// texto fixo: atribuir a tool a um agente ou ligar uma skill a ela muda a tela na hora.
/// </summary>
public class ListToolsQueryHandler : IRequestHandler<ListToolsQuery, IReadOnlyList<ToolDto>>
{
  private readonly IToolRepository _repository;
  private readonly IAgentRepository _agents;
  private readonly ISkillRepository _skills;
  private readonly IWorkflowRepository _workflows;
  private readonly IMcpServerRepository _servers;
  private readonly ICurrentUserService _currentUser;

  public ListToolsQueryHandler(
    IToolRepository repository,
    IAgentRepository agents,
    ISkillRepository skills,
    IWorkflowRepository workflows,
    IMcpServerRepository servers,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _agents = agents;
    _skills = skills;
    _workflows = workflows;
    _servers = servers;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<ToolDto>> Handle(ListToolsQuery query, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    var tools = (await _repository.ListActiveAsync(ct)).ApplyScope(scope).ToList();
    if (tools.Count == 0)
      return [];

    var agents = (await _agents.FindAsync(new ActiveAgentSpecification(), ct)).ApplyScope(scope).ToList();
    var skills = (await _skills.FindAsync(new ActiveSkillSpecification(), ct)).ApplyScope(scope).ToList();
    var workflows = (await _workflows.FindAsync(new ActiveWorkflowSpecification(), ct)).ApplyScope(scope).ToList();
    var servers = (await _servers.ListAllAsync(ct)).ApplyScope(scope).ToList();

    var usage = ToolUsageResolver.Resolve(tools, agents, skills, workflows);

    return tools
      .Select(t => t.ToDto() with
      {
        CanEdit = CatalogWritePolicy.CanEdit(_currentUser, t.ProjectId),
        ServerName = ToolUsageResolver.ResolveServerName(t, servers),
        UsedBy = usage.TryGetValue(t.Id, out var used) ? used : ToolUsageDto.Empty,
      })
      .ToList();
  }
}
