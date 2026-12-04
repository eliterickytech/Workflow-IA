namespace PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

/// <summary>
/// Artefato de saida declarado de um agente (RIC-73): o que o agente produz num
/// passo (nome do arquivo/tipo, obrigatoriedade, descricao). Antes vivia em
/// config.json -> agent_outputs (mapa externo keyed por agente); agora e uma
/// ligacao do proprio agente (SOLID: sem duplicacao).
///
/// <see cref="WorkflowVariants"/> (RIC-101) declara em QUAIS variantes de workflow
/// (basic/middle/sdd_simple) este output e produzido. Lista **vazia = vale para
/// todas as variantes** — agentes sem variante (ex.: code_reviewer) ficam
/// agnosticos sem caso especial. Antes da RIC-101 os tiers eram colapsados numa
/// uniao com tudo obrigatorio, o que fazia o workflow basic exigir o spec.md que
/// so o sdd-simple produz.
/// </summary>
public record AgentOutput(
  string Name,
  string Type,
  bool Required,
  string Description,
  IReadOnlyList<string>? WorkflowVariants = null)
{
  /// <summary>Variantes aplicaveis, nunca null (vazio = todas).</summary>
  public IReadOnlyList<string> WorkflowVariants { get; init; } =
    WorkflowVariants is { Count: > 0 } ? WorkflowVariants : System.Array.Empty<string>();

  /// <summary>
  /// Este output vale para a variante informada? Vazio (agnostico) vale sempre;
  /// variante nula/desconhecida tambem nao filtra (retorna tudo).
  /// </summary>
  public bool AppliesTo(string? variant)
    => WorkflowVariants.Count == 0
    || string.IsNullOrWhiteSpace(variant)
    || WorkflowVariants.Contains(variant, System.StringComparer.OrdinalIgnoreCase);
}
