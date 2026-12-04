using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class RemoveAgentSkillCommandHandler : IRequestHandler<RemoveAgentSkillCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public RemoveAgentSkillCommandHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(RemoveAgentSkillCommand cmd, CancellationToken ct)
  {
    var agent = await Load(cmd.AgentId, ct);
    var agentSkillId = AgentSkillId.FromString(cmd.AgentSkillId);
    var existing = agent.Skills.FirstOrDefault(s => s.Id == agentSkillId)
      ?? throw new InvalidAgentConfigurationException(
        $"Skill '{cmd.AgentSkillId}' nao encontrada no agente {agent.Name}.");

    AgentBlockPolicy.EnsureCanMutate(_currentUser, existing.ProjectId);
    agent.RemoveSkill(agentSkillId);
    await _repository.UpdateAsync(agent, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }

  private async Task<Domain.Aggregates.Agent.Agent> Load(string id, CancellationToken ct)
    => await _repository.GetByIdAsync(AgentId.FromString(id), ct)
       ?? throw new DomainException($"Agente '{id}' nao encontrado.");
}
