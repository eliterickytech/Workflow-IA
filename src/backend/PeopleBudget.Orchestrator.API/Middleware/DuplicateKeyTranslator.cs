using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Middleware;

/// <summary>
/// Traduz a violacao de indice unico do Mongo (E11000) em
/// <see cref="DuplicateResourceException"/> — PURA (mensagem -> excecao de dominio).
///
/// <para>Existe porque <c>POST /api/projects</c> com slug repetido e <c>POST /api/activities</c>
/// com code repetido devolviam <c>500 InternalError</c> (RIC-254): o cliente recebia "erro
/// inesperado" para uma entrada que o servidor sabia exatamente por que recusou, e
/// diagnosticar exigia abrir o banco. O conflito e previsto — a resposta e 409 com o campo.</para>
/// </summary>
public static partial class DuplicateKeyTranslator
{
  /// <summary>Indice unico -> (recurso, campo) que o usuario reconhece.</summary>
  private static readonly (string Index, string Resource, string Field)[] KnownIndexes =
  [
    ("idx_projects_slug", "projeto", "slug"),
    ("ix_code", "atividade", "code"),
    ("idx_memories_name", "memoria", "name"),
  ];

  /// <summary>
  /// Excecao de dominio equivalente, ou null quando a mensagem nao e violacao de unicidade.
  /// </summary>
  /// <param name="message">Texto da excecao do driver Mongo.</param>
  public static DuplicateResourceException? Translate(string? message)
  {
    if (string.IsNullOrWhiteSpace(message)) return null;
    if (!message.Contains("E11000", StringComparison.Ordinal)) return null;

    var index = IndexNameRegex().Match(message) is { Success: true } m
      ? m.Groups[1].Value
      : null;

    var known = KnownIndexes.FirstOrDefault(
      k => index is not null && index.Contains(k.Index, StringComparison.OrdinalIgnoreCase));

    var value = DuplicateValueRegex().Match(message) is { Success: true } v
      ? v.Groups[1].Value
      : null;

    if (known.Resource is null)
      return new DuplicateResourceException(
        "recurso",
        null,
        "Ja existe um registro com esse valor em um campo unico. "
        + $"Use outro valor{(index is null ? string.Empty : $" (indice '{index}')")}.");

    var detail = value is null ? string.Empty : $" '{value}'";
    return new DuplicateResourceException(
      known.Resource,
      known.Field,
      $"Ja existe {known.Resource} com {known.Field}{detail}. "
      + $"Escolha outro {known.Field} ou reutilize o registro existente.");
  }

  [GeneratedRegex(@"index:\s*([^\s]+)")]
  private static partial Regex IndexNameRegex();

  [GeneratedRegex(@"dup key:\s*\{[^:]*:\s*""([^""]*)""")]
  private static partial Regex DuplicateValueRegex();
}
