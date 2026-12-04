namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

/// <summary>Capacidades do usuario em um projeto (RIC-201): o que ele TEM
/// configurado, no mesmo vocabulario dos requisitos dos itens de catalogo
/// (<c>tracker:jira</c>, <c>repository:github</c>, <c>project:...</c>,
/// <c>harness:claude</c>). Resolvido do banco uma vez por execucao e comparado
/// com <see cref="CapabilityRequirement"/> pelo <see cref="CapabilityMatcher"/>.</summary>
public sealed class UserCapabilityProfile
{
  private readonly HashSet<string> _capabilities;

  private UserCapabilityProfile(IEnumerable<string> capabilities)
  {
    _capabilities = capabilities
      .Where(capability => !string.IsNullOrWhiteSpace(capability))
      .Select(capability => capability.Trim().ToLowerInvariant())
      .ToHashSet(StringComparer.Ordinal);
  }

  /// <summary>Perfil VAZIO: satisfaz apenas itens sem requisito (universais).
  /// Usado quando nao ha usuario resolvivel na chamada — falha segura, jamais
  /// libera o catalogo inteiro.</summary>
  public static UserCapabilityProfile Empty { get; } = new(Array.Empty<string>());

  public static UserCapabilityProfile FromCapabilities(IEnumerable<string> capabilities)
    => new(capabilities);

  /// <summary>Capacidades na forma canonica <c>namespace:valor</c>.</summary>
  public IReadOnlyCollection<string> Capabilities => _capabilities;

  public bool Has(string capability)
    => !string.IsNullOrWhiteSpace(capability) &&
       _capabilities.Contains(capability.Trim().ToLowerInvariant());

  public bool Has(CapabilityRequirement requirement)
    => _capabilities.Contains(requirement.ToString());

  /// <summary>Valores conhecidos de um namespace (ex.: todos os <c>harness:</c>),
  /// sem o prefixo. Usado para projetar vistas derivadas do perfil.</summary>
  public IReadOnlyCollection<string> ValuesOf(string capabilityNamespace)
  {
    var prefix = $"{capabilityNamespace.Trim().ToLowerInvariant()}{CapabilityRequirement.Separator}";
    return _capabilities
      .Where(capability => capability.StartsWith(prefix, StringComparison.Ordinal))
      .Select(capability => capability[prefix.Length..])
      .ToList();
  }
}
