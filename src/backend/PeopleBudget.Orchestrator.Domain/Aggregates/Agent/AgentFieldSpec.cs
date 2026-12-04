using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

/// <summary>
/// Campo estruturado que o agente deve emitir junto da saida textual, base do
/// roteamento por condicao no grafo.
///
/// Distinto de <see cref="AgentOutput"/>: aquele declara ARQUIVOS que o agente
/// produz (caminho, tipo de documento, obrigatoriedade); este declara CAMPOS
/// consultaveis por uma aresta do workflow. Sao contratos diferentes e nao devem
/// ser fundidos.
/// </summary>
/// <param name="Name">Chave do campo, como aparece no bloco emitido e como a
/// rota o consulta (ex.: <c>scope</c>).</param>
/// <param name="Type">Forma esperada do valor.</param>
/// <param name="Required">Ausencia de campo obrigatorio e violacao de contrato
/// e dispara a repeticao com instrucao reforcada.</param>
/// <param name="AllowedValues">Conjunto fechado de valores aceitos. Vazio =
/// campo livre. Preenchido, permite validar a rota ja em design-time.</param>
/// <param name="Description">Explicacao dada ao agente no prompt.</param>
public record AgentFieldSpec(
  string Name,
  EAgentFieldType Type,
  bool Required,
  IReadOnlyList<string> AllowedValues,
  string Description,
  AgentFieldEmptyCondition? EmptyAllowedWhen = null);

/// <summary>Excecao de lista vazia, condicionada a outro campo e a evidencia obrigatoria.</summary>
public sealed record AgentFieldEmptyCondition(string Field, string Value, string EvidenceField);
