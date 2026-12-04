using System.Text;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Monta a instrucao do agente combinando FORMA (secoes na ordem) com
/// DADOS (o que o agente preenche), RIC-213.
///
/// Secao SLOT vem do dado do agente; secao FIXA vem do texto da forma, igual
/// para todos. Secao SLOT sem dado e OMITIDA — cabecalho vazio no prompt e
/// ruido, e foi justamente o tipo de coisa que a RIC-211 removeu.</summary>
public static class PromptFormRenderer
{
  public static string Render(AgentAggregate agent, PromptForm form)
  {
    var builder = new StringBuilder();

    foreach (var section in form.Sections.OrderBy(s => s.Order))
    {
      var body = ResolveSection(agent, section);
      if (string.IsNullOrWhiteSpace(body))
        continue;

      if (builder.Length > 0)
        builder.Append('\n');

      if (section.EmitHeader)
        builder.Append('#').Append(section.Key).Append('\n');

      builder.Append(body.Trim()).Append('\n');
    }

    return builder.ToString().TrimEnd();
  }

  private static string? ResolveSection(AgentAggregate agent, PromptFormSection section)
    => section.IsSlot
      ? agent.SectionData.TryGetValue(section.Key, out var data) ? data : null
      : section.Template;
}
