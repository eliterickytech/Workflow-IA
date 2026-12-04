using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

/// <summary>
/// Substitui o contrato de campos estruturados do agente. Espelha
/// <see cref="ReplaceAgentOutputsCommandHandler"/>: substituicao total, mesma
/// politica de bloqueio por projeto.
/// </summary>
public class ReplaceAgentFieldsCommandHandler : IRequestHandler<ReplaceAgentFieldsCommand, AgentDto>
{
  private readonly IAgentRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ReplaceAgentFieldsCommandHandler(IAgentRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<AgentDto> Handle(ReplaceAgentFieldsCommand command, CancellationToken ct)
  {
    var agent = await _repository.GetByIdAsync(new AgentId(Guid.Parse(command.Id)), ct)
      ?? throw new AgentNotFoundException($"Agent '{command.Id}' not found.");

    AgentBlockPolicy.EnsureCanMutateAgent(_currentUser, agent.ProjectId);

    var fields = (command.Request.Fields ?? new List<AgentFieldSpecDto>())
      .Select(field => new AgentFieldSpec(
        field.Name,
        Enum.TryParse<EAgentFieldType>(field.Type, ignoreCase: true, out var type) ? type : EAgentFieldType.Text,
        field.Required,
        field.AllowedValues ?? new List<string>(),
        field.Description,
        field.EmptyAllowedWhen));

    agent.ReplaceFields(fields, command.ActorUserId);

    await _repository.UpdateAsync(agent, ct);
    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    return agent.ToDto(scope);
  }
}
