using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Agents;

/// <summary>Preview do texto final da instrucao do agente (RIC-213): forma +
/// dados passados pelo <see cref="PromptFormRenderer"/>, exatamente como o
/// runtime monta. Agente sem forma devolve texto vazio com
/// <c>UsesForm=false</c> — nao ha o que renderizar pelo caminho novo.</summary>
public record GetAgentRenderedPromptQuery(string Id) : IRequest<AgentRenderedPromptDto>;

public class GetAgentRenderedPromptQueryHandler
  : IRequestHandler<GetAgentRenderedPromptQuery, AgentRenderedPromptDto>
{
  private readonly IAgentRepository _repository;
  private readonly IPromptFormRepository _promptForms;
  private readonly ICurrentUserService _currentUser;

  public GetAgentRenderedPromptQueryHandler(
    IAgentRepository repository,
    IPromptFormRepository promptForms,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _promptForms = promptForms;
    _currentUser = currentUser;
  }

  public async Task<AgentRenderedPromptDto> Handle(
    GetAgentRenderedPromptQuery query,
    CancellationToken ct)
  {
    var agent = await _repository.GetByIdAsync(new AgentId(Guid.Parse(query.Id)), ct)
      ?? throw new AgentNotFoundException($"Agent '{query.Id}' not found.");

    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    if (agent.ProjectId is Guid owner && !scope.Allows(owner))
      throw new AgentNotFoundException($"Agent '{query.Id}' not found.");

    var form = await AgentPromptFormLoader.LoadAsync(agent, _promptForms, ct);
    var agentId = agent.Id.Value.ToString();

    if (form is null)
      return new AgentRenderedPromptDto(agentId, false, null, null, string.Empty);

    return new AgentRenderedPromptDto(
      agentId,
      true,
      form.Name,
      form.Version,
      PromptFormRenderer.Render(agent, form));
  }
}
