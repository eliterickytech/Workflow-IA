namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;

/// <summary>
/// Resultado da extracao dos campos estruturados da saida de um agente.
///
/// Nunca representa erro fatal: saida de LLM erra formato por natureza, entao o
/// parser devolve o que conseguiu extrair mais a lista de violacoes, e quem
/// chama decide se repete o step ou segue.
/// </summary>
/// <param name="Fields">Campos extraidos, sempre normalizados para lista de
/// strings, casando com o envelope de transicao.</param>
/// <param name="Violations">Descricoes legiveis do que nao bateu com o
/// contrato. Vazio = saida conforme.</param>
public sealed record StepFieldsParseResult(
  IReadOnlyDictionary<string, IReadOnlyList<string>> Fields,
  IReadOnlyList<string> Violations,
  IReadOnlyList<string>? Warnings = null)
{
  /// <summary>True quando ha algo a corrigir com uma nova tentativa.</summary>
  public bool HasViolations => Violations.Count > 0;

  /// <summary>Resultado vazio e conforme, usado quando o agente nao tem
  /// contrato declarado.</summary>
  public static StepFieldsParseResult Empty { get; } = new(
    new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
    Array.Empty<string>());
}
