using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class AddInstructionCommandHandler : IRequestHandler<AddInstructionCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public AddInstructionCommandHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(AddInstructionCommand command, CancellationToken ct)
  {
    var agentId = new AgentId(Guid.Parse(command.AgentId));
    var agent = await _repository.GetByIdAsync(agentId, ct)
      ?? throw new AgentNotFoundException($"Agent '{command.AgentId}' not found.");

    var req = command.Request;
    var requested = Guid.TryParse(req.ProjectId, out var rp) ? rp : (Guid?)null;
    var targetProjectId = AgentBlockPolicy.ResolveTargetProjectId(_currentUser, requested);
    agent.AddInstruction(req.Category, req.Content, req.Order, targetProjectId);

    await _repository.UpdateAsync(agent, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }
}
