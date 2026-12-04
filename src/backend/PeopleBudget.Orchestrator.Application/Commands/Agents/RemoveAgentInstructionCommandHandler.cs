using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class RemoveAgentInstructionCommandHandler : IRequestHandler<RemoveAgentInstructionCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public RemoveAgentInstructionCommandHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(RemoveAgentInstructionCommand cmd, CancellationToken ct)
  {
    var agent = await Load(cmd.AgentId, ct);
    var instructionId = AgentInstructionId.FromString(cmd.InstructionId);
    var existing = agent.Instructions.FirstOrDefault(i => i.Id == instructionId)
      ?? throw new InvalidAgentConfigurationException(
        $"Instrucao '{cmd.InstructionId}' nao encontrada no agente {agent.Name}.");

    AgentBlockPolicy.EnsureCanMutate(_currentUser, existing.ProjectId);
    agent.RemoveInstruction(instructionId);
    await _repository.UpdateAsync(agent, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }

  private async Task<Domain.Aggregates.Agent.Agent> Load(string id, CancellationToken ct)
    => await _repository.GetByIdAsync(AgentId.FromString(id), ct)
       ?? throw new DomainException($"Agente '{id}' nao encontrado.");
}
