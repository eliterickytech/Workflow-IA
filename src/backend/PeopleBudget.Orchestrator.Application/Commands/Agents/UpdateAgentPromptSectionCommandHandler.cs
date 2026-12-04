using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

/// <summary>Atualiza uma unica secao do <c>SectionData</c> do agente. A chave
/// precisa existir na forma adotada e precisa ser um SLOT: gravar dado numa
/// secao FIXA seria mudanca invisivel, porque o renderizador usa o texto da
/// forma nesse caso.</summary>
public class UpdateAgentPromptSectionCommandHandler
  : IRequestHandler<UpdateAgentPromptSectionCommand, AgentPromptSectionsDto>
{
  private readonly IAgentRepository _repository;
  private readonly IPromptFormRepository _promptForms;
  private readonly ICurrentUserService _currentUser;

  public UpdateAgentPromptSectionCommandHandler(
    IAgentRepository repository,
    IPromptFormRepository promptForms,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _promptForms = promptForms;
    _currentUser = currentUser;
  }

  public async Task<AgentPromptSectionsDto> Handle(
    UpdateAgentPromptSectionCommand command,
    CancellationToken ct)
  {
    var agent = await _repository.GetByIdAsync(new AgentId(Guid.Parse(command.Id)), ct)
      ?? throw new AgentNotFoundException($"Agent '{command.Id}' not found.");

    AgentBlockPolicy.EnsureCanMutateAgent(_currentUser, agent.ProjectId);

    var formId = agent.PromptFormId
      ?? throw new InvalidAgentConfigurationException(
        $"Agente '{agent.Name}' ainda nao adotou uma forma de prompt: nao ha edicao por secao.");

    var form = await _promptForms.GetByIdAsync(formId, ct)
      ?? throw new InvalidAgentConfigurationException(
        $"Forma de prompt '{formId.Value}' adotada pelo agente '{agent.Name}' nao foi encontrada.");

    var requestedKey = (command.SectionKey ?? string.Empty).Trim();
    var section = form.Sections
      .FirstOrDefault(item => item.Key.Equals(requestedKey, StringComparison.OrdinalIgnoreCase))
      ?? throw new InvalidAgentConfigurationException(
        $"Secao '{requestedKey}' nao existe na forma '{form.Name}'. Secoes validas: " +
        $"{string.Join(", ", form.Sections.OrderBy(item => item.Order).Select(item => item.Key))}.");

    if (!section.IsSlot)
      throw new InvalidAgentConfigurationException(
        $"Secao '{section.Key}' e fixa na forma '{form.Name}': o texto vale para todos os agentes e nao aceita conteudo por agente.");

    var sectionData = new Dictionary<string, string>(agent.SectionData, StringComparer.OrdinalIgnoreCase);
    var content = (command.Content ?? string.Empty).Trim();

    if (content.Length == 0)
      sectionData.Remove(section.Key);
    else
      sectionData[section.Key] = content;

    agent.AdoptPromptForm(formId, sectionData);
    await _repository.UpdateAsync(agent, ct);

    return AgentPromptFormLoader.ToSectionsDto(agent, form);
  }
}
