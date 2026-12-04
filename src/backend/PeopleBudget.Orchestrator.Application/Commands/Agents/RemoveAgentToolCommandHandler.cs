using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class RemoveAgentToolCommandHandler : IRequestHandler<RemoveAgentToolCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public RemoveAgentToolCommandHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(RemoveAgentToolCommand cmd, CancellationToken ct)
  {
    var agent = await Load(cmd.AgentId, ct);
    var agentToolId = AgentToolId.FromString(cmd.ToolId);
    var existing = agent.Tools.FirstOrDefault(t => t.Id == agentToolId)
      ?? throw new InvalidAgentConfigurationException(
        $"Tool '{cmd.ToolId}' nao encontrada no agente {agent.Name}.");

    AgentBlockPolicy.EnsureCanMutate(_currentUser, existing.ProjectId);
    agent.RemoveTool(agentToolId);
    await _repository.UpdateAsync(agent, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }

  private async Task<Domain.Aggregates.Agent.Agent> Load(string id, CancellationToken ct)
    => await _repository.GetByIdAsync(AgentId.FromString(id), ct)
       ?? throw new DomainException($"Agente '{id}' nao encontrado.");
}
