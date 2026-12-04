using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Application.Queries.CatalogSync;

/// <summary>Varre os agentes ativos e reporta referencias penduradas (skill/tool/
/// subagente inexistentes). Somente leitura. O binding skill -> servidor MCP por
/// NOME e propositalmente tolerante (o cadastro pode preceder/suceder o vinculo),
/// entao nao entra neste relatorio; aqui checamos apenas FKs por Id.</summary>
public record GetCatalogIntegrityReportQuery : IRequest<CatalogIntegrityReportDto>;

public sealed class GetCatalogIntegrityReportQueryHandler
  : IRequestHandler<GetCatalogIntegrityReportQuery, CatalogIntegrityReportDto>
{
  private readonly IAgentRepository _agents;
  private readonly ISkillRepository _skills;
  private readonly IToolRepository _tools;

  public GetCatalogIntegrityReportQueryHandler(
    IAgentRepository agents, ISkillRepository skills, IToolRepository tools)
  {
    _agents = agents;
    _skills = skills;
    _tools = tools;
  }

  public async Task<CatalogIntegrityReportDto> Handle(
    GetCatalogIntegrityReportQuery request, CancellationToken cancellationToken)
  {
    var agents = await _agents.FindAsync(new ActiveAgentSpecification(), cancellationToken);

    var dangling = new List<DanglingReferenceDto>();
    var skillExists = new Dictionary<Guid, bool>();
    var toolExists = new Dictionary<Guid, bool>();
    var agentExists = new Dictionary<Guid, bool>();

    foreach (var agent in agents)
      agentExists[agent.Id.Value] = true;

    foreach (var agent in agents)
    {
      var sourceId = agent.Id.Value.ToString();

      foreach (var assignment in agent.Skills)
      {
        var exists = await ExistsAsync(skillExists, assignment.SkillId.Value,
          () => _skills.GetByIdAsync(assignment.SkillId, cancellationToken));
        if (!exists)
          dangling.Add(new DanglingReferenceDto(
            "Agent", sourceId, agent.Name, "skill", assignment.SkillId.Value.ToString()));
      }

      foreach (var assignment in agent.Tools)
      {
        var exists = await ExistsAsync(toolExists, assignment.ToolId.Value,
          () => _tools.GetByIdAsync(assignment.ToolId, cancellationToken));
        if (!exists)
          dangling.Add(new DanglingReferenceDto(
            "Agent", sourceId, agent.Name, "tool", assignment.ToolId.Value.ToString()));
      }

      foreach (var subAgentId in agent.SubAgentIds)
      {
        var exists = await ExistsAsync(agentExists, subAgentId.Value,
          () => _agents.GetByIdAsync(subAgentId, cancellationToken));
        if (!exists)
          dangling.Add(new DanglingReferenceDto(
            "Agent", sourceId, agent.Name, "subAgent", subAgentId.Value.ToString()));
      }
    }

    return new CatalogIntegrityReportDto(agents.Count, dangling.Count, dangling);
  }

  private static async Task<bool> ExistsAsync<T>(
    Dictionary<Guid, bool> cache, Guid id, Func<Task<T?>> load) where T : class
  {
    if (cache.TryGetValue(id, out var known))
      return known;

    var exists = await load() is not null;
    cache[id] = exists;
    return exists;
  }
}
