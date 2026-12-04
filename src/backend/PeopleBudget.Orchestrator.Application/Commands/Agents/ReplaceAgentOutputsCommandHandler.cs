using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class ReplaceAgentOutputsCommandHandler : IRequestHandler<ReplaceAgentOutputsCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ReplaceAgentOutputsCommandHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(ReplaceAgentOutputsCommand command, CancellationToken ct)
  {
    var agent = await _repository.GetByIdAsync(new AgentId(Guid.Parse(command.Id)), ct)
      ?? throw new AgentNotFoundException($"Agent '{command.Id}' not found.");

    AgentBlockPolicy.EnsureCanMutateAgent(_currentUser, agent.ProjectId);

    var outputs = (command.Request.Outputs ?? new List<AgentOutputDto>())
      .Select(o => new AgentOutput(o.Name, o.Type, o.Required, o.Description, o.WorkflowVariants));

    agent.ReplaceOutputs(outputs, command.ActorUserId);

    await _repository.UpdateAsync(agent, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }
}
