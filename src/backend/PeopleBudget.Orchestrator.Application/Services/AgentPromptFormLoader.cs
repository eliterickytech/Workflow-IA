using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Resolucao da FORMA adotada por um agente e projecao dela para a tela
/// de edicao por secao (RIC-213). Fica fora dos handlers porque a query de
/// secoes, a query de preview e o command de gravacao precisam exatamente da
/// mesma resolucao — duplica-la abriria espaco para as tres divergirem.</summary>
public static class AgentPromptFormLoader
{
  /// <summary>Forma adotada pelo agente, ou <c>null</c> quando ele ainda nao
  /// migrou (<c>PromptFormId</c> nulo) ou quando a forma referenciada nao existe
  /// mais. Nos dois casos nao ha edicao por secao possivel, e o chamador trata
  /// igual: a tela avisa que o agente segue no formato antigo.</summary>
  public static async Task<PromptForm?> LoadAsync(
    AgentAggregate agent,
    IPromptFormRepository promptForms,
    CancellationToken ct = default)
    => agent.PromptFormId is null
      ? null
      : await promptForms.GetByIdAsync(agent.PromptFormId, ct);

  /// <summary>Secoes da forma na ordem de renderizacao, cada uma com o dado
  /// atual do agente. Secao FIXA nao tem dado por agente: o conteudo volta vazio
  /// e o texto que vale esta no <c>Template</c>.</summary>
  public static AgentPromptSectionsDto ToSectionsDto(AgentAggregate agent, PromptForm? form)
  {
    var agentId = agent.Id.Value.ToString();

    if (form is null)
      return new AgentPromptSectionsDto(agentId, false, null, null, null, new List<AgentPromptSectionDto>());

    var sections = form.Sections
      .OrderBy(section => section.Order)
      .Select(section => new AgentPromptSectionDto(
        section.Key,
        section.Order,
        section.IsSlot,
        section.Template,
        ResolveContent(agent, section)))
      .ToList();

    return new AgentPromptSectionsDto(
      agentId,
      true,
      form.Id.Value.ToString(),
      form.Name,
      form.Version,
      sections);
  }

  private static string ResolveContent(AgentAggregate agent, PromptFormSection section)
    => section.IsSlot && agent.SectionData.TryGetValue(section.Key, out var content)
      ? content
      : string.Empty;
}
