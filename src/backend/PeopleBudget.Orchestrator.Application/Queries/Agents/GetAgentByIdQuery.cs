using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Agents;

public record GetAgentByIdQuery(string Id) : IRequest<AgentDto>;

public class GetAgentByIdQueryHandler : IRequestHandler<GetAgentByIdQuery, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetAgentByIdQueryHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(GetAgentByIdQuery query, CancellationToken ct)
  {
    var agentId = new AgentId(Guid.Parse(query.Id));
    var agent = await _repository.GetByIdAsync(agentId, ct)
      ?? throw new AgentNotFoundException($"Agent '{query.Id}' not found.");

    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    if (agent.ProjectId is Guid owner && !scope.Allows(owner))
      throw new AgentNotFoundException($"Agent '{query.Id}' not found.");

    return agent.ToDto(scope);
  }
}
