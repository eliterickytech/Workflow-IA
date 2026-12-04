using System.Globalization;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Leitura defensiva dos argumentos que chegam do modelo. Os valores vem de JSON
/// desserializado como <see cref="object"/>, entao nem o tipo nem a presenca sao
/// garantidos: numero pode chegar como texto e opcional pode chegar como string
/// vazia. Concentrar a coercao aqui evita que cada conjunto de tools invente a
/// propria regra e trate "" e ausencia de formas diferentes.
/// </summary>
public static class NativeMcpArguments
{
  /// <summary>Le um argumento obrigatorio; ausente ou vazio vira erro de argumento.</summary>
  public static string Required(IReadOnlyDictionary<string, object> arguments, string key)
  {
    if (!arguments.TryGetValue(key, out var raw) || raw is null)
      throw new ArgumentException($"Parametro obrigatorio ausente: '{key}'.");

    var value = raw.ToString();
    return string.IsNullOrWhiteSpace(value)
      ? throw new ArgumentException($"Parametro obrigatorio vazio: '{key}'.")
      : value;
  }

  /// <summary>Le um argumento opcional; ausente ou vazio vira <c>null</c>.</summary>
  public static string? Optional(IReadOnlyDictionary<string, object> arguments, string key)
  {
    if (!arguments.TryGetValue(key, out var raw) || raw is null)
      return null;

    var value = raw.ToString();
    return string.IsNullOrWhiteSpace(value) ? null : value;
  }

  /// <summary>Le um inteiro opcional, caindo no padrao quando ausente ou nao numerico.</summary>
  public static int OptionalInt(IReadOnlyDictionary<string, object> arguments, string key, int fallback)
  {
    if (!arguments.TryGetValue(key, out var raw) || raw is null)
      return fallback;

    return raw switch
    {
      int value => value,
      long value => (int)value,
      double value => (int)value,
      decimal value => (int)value,
      _ => int.TryParse(raw.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
        ? parsed
        : fallback
    };
  }

  /// <summary>
  /// Le um decimal opcional, caindo no padrao quando ausente ou nao numerico.
  ///
  /// A cultura e fixada em invariante de proposito. O JSON que chega do modelo usa
  /// PONTO como separador decimal, e a maquina de desenvolvimento roda em pt-BR:
  /// com a cultura corrente, <c>"1.11"</c> e lido como separador de MILHAR e vira
  /// <c>111</c>. Em <c>StepOrder</c>, que e decimal justamente para representar
  /// 1.11 e 1.99, isso aprovaria o passo errado sem nenhum erro visivel.
  /// </summary>
  public static decimal OptionalDecimal(IReadOnlyDictionary<string, object> arguments, string key, decimal fallback)
  {
    if (!arguments.TryGetValue(key, out var raw) || raw is null)
      return fallback;

    return raw switch
    {
      decimal value => value,
      double value => (decimal)value,
      float value => (decimal)value,
      int value => value,
      long value => value,
      _ => decimal.TryParse(raw.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
        ? parsed
        : fallback
    };
  }

  /// <summary>Le um booleano opcional, caindo no padrao quando ausente ou nao booleano.</summary>
  public static bool OptionalBool(IReadOnlyDictionary<string, object> arguments, string key, bool fallback)
    => arguments.TryGetValue(key, out var raw) && bool.TryParse(raw?.ToString(), out var parsed)
      ? parsed
      : fallback;
}
