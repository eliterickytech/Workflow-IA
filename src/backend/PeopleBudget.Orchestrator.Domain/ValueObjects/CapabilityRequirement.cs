using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

/// <summary>Requisito de aplicabilidade de um item de catalogo (RIC-201), no
/// formato <c>namespace:valor</c> — ex.: <c>tracker:jira</c>. Namespaces em uso:
/// <c>tracker</c>, <c>repository</c>, <c>project</c> e <c>harness</c>.
/// Normalizado para minusculas para casar com o perfil do usuario.</summary>
public sealed record CapabilityRequirement(string Namespace, string Value)
{
  public const char Separator = ':';

  /// <summary>Forma canonica <c>namespace:valor</c>, ja normalizada.</summary>
  public override string ToString() => $"{Namespace}{Separator}{Value}";

  /// <summary>Interpreta <c>namespace:valor</c>. Retorna false para entrada
  /// nula/vazia, sem separador, com namespace vazio ou com valor vazio — o
  /// consumidor decide o que fazer com a entrada invalida.</summary>
  public static bool TryParse(string? raw, out CapabilityRequirement? requirement)
  {
    requirement = null;
    if (string.IsNullOrWhiteSpace(raw))
      return false;

    var trimmed = raw.Trim();
    var separatorIndex = trimmed.IndexOf(Separator);
    if (separatorIndex <= 0 || separatorIndex == trimmed.Length - 1)
      return false;

    var ns = trimmed[..separatorIndex].Trim().ToLowerInvariant();
    var value = trimmed[(separatorIndex + 1)..].Trim().ToLowerInvariant();
    if (ns.Length == 0 || value.Length == 0)
      return false;

    requirement = new CapabilityRequirement(ns, value);
    return true;
  }

  /// <summary>Interpreta ou lanca. Use em caminho de escrita (cadastro), onde a
  /// entrada invalida deve virar erro visivel.</summary>
  public static CapabilityRequirement Parse(string raw)
    => TryParse(raw, out var requirement) && requirement is not null
      ? requirement
      : throw new DomainException(
          $"Requisito de capacidade invalido: '{raw}'. Formato esperado: 'namespace:valor' (ex.: 'tracker:jira').");

  /// <summary>Normaliza uma lista de requisitos para a forma canonica, sem
  /// duplicatas e em ordem estavel. Entrada nula/vazia devolve lista vazia
  /// (item universal); entrada invalida lanca <see cref="DomainException"/>.</summary>
  public static List<string> Normalize(IEnumerable<string>? raw)
    => (raw ?? Enumerable.Empty<string>())
      .Where(value => !string.IsNullOrWhiteSpace(value))
      .Select(value => Parse(value).ToString())
      .Distinct(StringComparer.Ordinal)
      .OrderBy(value => value, StringComparer.Ordinal)
      .ToList();
}
