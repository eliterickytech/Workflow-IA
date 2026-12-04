using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class CreateAgentCommandHandler : IRequestHandler<CreateAgentCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public CreateAgentCommandHandler(
    IAgentRepository repository,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _repository = repository;
    _bootstrap = bootstrap;
  }

  public async Task<AgentDto> Handle(CreateAgentCommand command, CancellationToken ct)
  {
    var req = command.Request;

    var agent = Agent.Create(
      req.Name,
      req.Description,
      command.ActorUserId,
      req.DisplayName);

    await _repository.AddAsync(agent, ct);
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(agent.ProjectId, command.ActorUserId, ct);
    return agent.ToDto();
  }
}
