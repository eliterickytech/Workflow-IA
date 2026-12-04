using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Agents;

/// <summary>Secoes da FORMA do prompt com o dado atual do agente (RIC-213),
/// para a edicao por secao no Portal.</summary>
public record GetAgentPromptSectionsQuery(string Id) : IRequest<AgentPromptSectionsDto>;

public class GetAgentPromptSectionsQueryHandler
  : IRequestHandler<GetAgentPromptSectionsQuery, AgentPromptSectionsDto>
{
  private readonly IAgentRepository _repository;
  private readonly IPromptFormRepository _promptForms;
  private readonly ICurrentUserService _currentUser;

  public GetAgentPromptSectionsQueryHandler(
    IAgentRepository repository,
    IPromptFormRepository promptForms,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _promptForms = promptForms;
    _currentUser = currentUser;
  }

  public async Task<AgentPromptSectionsDto> Handle(
    GetAgentPromptSectionsQuery query,
    CancellationToken ct)
  {
    var agent = await _repository.GetByIdAsync(new AgentId(Guid.Parse(query.Id)), ct)
      ?? throw new AgentNotFoundException($"Agent '{query.Id}' not found.");

    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    if (agent.ProjectId is Guid owner && !scope.Allows(owner))
      throw new AgentNotFoundException($"Agent '{query.Id}' not found.");

    var form = await AgentPromptFormLoader.LoadAsync(agent, _promptForms, ct);

    return AgentPromptFormLoader.ToSectionsDto(agent, form);
  }
}
