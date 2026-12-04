namespace PeopleBudget.Orchestrator.Domain.SeedWork;

/// <summary>
/// Normalizacao de listas de texto livre dos aggregates curados (tags de padrao de solucao,
/// passos de playbook): apara cada item, descarta os vazios e limita a quantidade. Uma regra so,
/// para os dois cadastros nao divergirem no que aceitam.
/// </summary>
public static class TextList
{
  /// <summary>Apara, descarta vazios e corta em <paramref name="maxItems"/> itens.</summary>
  /// <param name="values">Itens informados (pode ser nulo).</param>
  /// <param name="maxItems">Quantidade maxima mantida.</param>
  /// <param name="distinct">Quando true, remove repetidos sem diferenciar maiusculas.</param>
  /// <returns>Lista nova, na ordem informada.</returns>
  public static List<string> Normalize(IEnumerable<string>? values, int maxItems, bool distinct)
  {
    var items = (values ?? Array.Empty<string>())
      .Where(v => !string.IsNullOrWhiteSpace(v))
      .Select(v => v.Trim());

    if (distinct)
      items = items.Distinct(StringComparer.OrdinalIgnoreCase);

    return items.Take(maxItems).ToList();
  }

  /// <summary>Texto opcional: nulo quando vazio, aparado quando preenchido.</summary>
  /// <param name="value">Texto informado.</param>
  public static string? Optional(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

  /// <summary>Texto obrigatorio: aparado, ou <see cref="ArgumentException"/> quando vazio.</summary>
  /// <param name="value">Texto informado.</param>
  /// <param name="message">Mensagem do erro, em portugues, mostrada ao usuario.</param>
  /// <param name="paramName">Nome do parametro para a excecao.</param>
  public static string Required(string? value, string message, string paramName)
    => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException(message, paramName) : value.Trim();

  /// <summary>Chave de ISSUE opcional (ex.: ric-282 vira RIC-282); nula quando vazia.</summary>
  /// <param name="issue">Chave informada.</param>
  public static string? IssueKey(string? issue)
    => Optional(issue)?.ToUpperInvariant();
}
