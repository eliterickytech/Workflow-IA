namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Traduz o agent-id que o workflow passa (<c>product_owner_basic</c>) para o nome canonico do
/// agente no catalogo (<c>ProductOwner</c>), e isola a variante (RIC-101).
///
/// O <c>step_completion</c> recebe <c>--agent-id</c> com sufixo de variante e <c>--workflow</c>
/// com a variante. O catalogo da API guarda o agente pelo nome PascalCase, sem variante — por isso
/// o lookup por nome exato falhava e caia no config. Aqui o sufixo e removido e o snake_case vira
/// PascalCase para casar com o catalogo.
/// </summary>
public static class AgentIdConvention
{
  private static readonly string[] VariantSuffixes = { "sdd_simple", "middle", "basic" };

  /// <summary>Nome canonico do agente (PascalCase), sem o sufixo de variante.</summary>
  public static string CanonicalName(string agentId)
  {
    if (string.IsNullOrWhiteSpace(agentId)) return string.Empty;

    var trimmed = agentId.Trim();
    foreach (var variant in VariantSuffixes)
    {
      var suffix = "_" + variant;
      if (trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
      {
        trimmed = trimmed[..^suffix.Length];
        break;
      }
    }

    return string.Concat(trimmed
      .Split('_', StringSplitOptions.RemoveEmptyEntries)
      .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
  }
}
