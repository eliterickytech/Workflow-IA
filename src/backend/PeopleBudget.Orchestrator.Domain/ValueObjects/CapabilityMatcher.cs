namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

/// <summary>Decide se um item de catalogo se aplica a um perfil (RIC-201).
/// Semantica de label selector: dentro de um mesmo namespace os requisitos sao
/// ALTERNATIVAS (OR); entre namespaces distintos todos precisam ser satisfeitos
/// (AND). Lista vazia = item UNIVERSAL. Requisito ilegivel nao e satisfeito
/// (falha segura: erro de digitacao esconde o item em vez de distribui-lo).
///
/// Implementacao UNICA compartilhada por sincronizacao e runtime — a divergencia
/// entre os dois e o pior cenario possivel (instruir o uso de um arquivo que nao
/// foi materializado).</summary>
public static class CapabilityMatcher
{
  public static bool IsApplicable(
    IReadOnlyCollection<string>? requires,
    UserCapabilityProfile profile)
  {
    if (requires is null || requires.Count == 0)
      return true;

    var byNamespace = new Dictionary<string, bool>(StringComparer.Ordinal);

    foreach (var raw in requires)
    {
      if (!CapabilityRequirement.TryParse(raw, out var requirement) || requirement is null)
        return false;

      var satisfied = profile.Has(requirement);
      byNamespace[requirement.Namespace] =
        byNamespace.TryGetValue(requirement.Namespace, out var previous) && previous || satisfied;
    }

    return byNamespace.Values.All(satisfied => satisfied);
  }
}
