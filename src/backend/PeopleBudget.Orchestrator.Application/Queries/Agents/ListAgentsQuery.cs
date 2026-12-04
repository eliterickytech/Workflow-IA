using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Application.Queries.Agents;

public record ListAgentsQuery(Guid? ProjectId = null) : IRequest<IReadOnlyList<AgentDto>>;

public class ListAgentsQueryHandler : IRequestHandler<ListAgentsQuery, IReadOnlyList<AgentDto>>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListAgentsQueryHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<AgentDto>> Handle(ListAgentsQuery query, CancellationToken ct)
  {
    var agents = await _repository.FindAsync(new ActiveAgentSpecification(), ct);

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    return agents.ApplyScope(scope).Select(a => a.ToDto(scope)).ToList();
  }
}
