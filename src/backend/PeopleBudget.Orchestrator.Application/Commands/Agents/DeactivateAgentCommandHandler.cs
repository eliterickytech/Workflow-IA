using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public class DeactivateAgentCommandHandler : IRequestHandler<DeactivateAgentCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public DeactivateAgentCommandHandler(
    IAgentRepository repository,
    ICurrentUserService currentUser,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _repository = repository;
    _currentUser = currentUser;
    _bootstrap = bootstrap;
  }

  public async Task<AgentDto> Handle(DeactivateAgentCommand command, CancellationToken ct)
  {
    var agent = await _repository.GetByIdAsync(new AgentId(Guid.Parse(command.Id)), ct)
      ?? throw new AgentNotFoundException($"Agent '{command.Id}' not found.");

    AgentBlockPolicy.EnsureCanMutateAgent(_currentUser, agent.ProjectId);

    agent.Deactivate();
    await _repository.UpdateAsync(agent, ct);
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(agent.ProjectId, _currentUser.UserId ?? Guid.Empty, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }
}
