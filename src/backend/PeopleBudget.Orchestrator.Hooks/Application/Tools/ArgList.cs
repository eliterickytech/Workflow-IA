namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Parser minimo de argumentos estilo <c>argparse</c> para as tools:
/// <c>--flag valor</c>, <c>--switch</c> (booleana sem valor) e posicionais
/// (ex.: o subcomando <c>start-step</c> de <c>track_activity</c>). Tolerante:
/// nunca lanca — valor ausente vira null e o proprio tool decide se e erro de uso.
/// </summary>
public sealed class ArgList
{
  private readonly Dictionary<string, string?> _options = new(StringComparer.Ordinal);
  private readonly HashSet<string> _switches = new(StringComparer.Ordinal);
  private readonly List<string> _positionals = new();

  public ArgList(IReadOnlyList<string> args)
  {
    for (var i = 0; i < args.Count; i++)
    {
      var token = args[i];
      if (token.StartsWith("--", StringComparison.Ordinal))
      {
        var name = token[2..];
        var hasValue = i + 1 < args.Count
          && !args[i + 1].StartsWith("--", StringComparison.Ordinal);
        if (hasValue)
        {
          _options[name] = args[++i];
        }
        else
        {
          _switches.Add(name);
          _options[name] = null;
        }
      }
      else
      {
        _positionals.Add(token);
      }
    }
  }

  /// <summary>Primeiro posicional (o subcomando), ou null.</summary>
  public string? Command => _positionals.Count > 0 ? _positionals[0] : null;

  public IReadOnlyList<string> Positionals => _positionals;

  public string? Get(string name) => _options.TryGetValue(name, out var v) ? v : null;

  public string GetOr(string name, string fallback) => Get(name) ?? fallback;

  public bool Has(string name) => _options.ContainsKey(name) || _switches.Contains(name);

  public bool Flag(string name) => _switches.Contains(name)
    || (Get(name) is { } v && (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase)));

  public int GetInt(string name, int fallback)
    => int.TryParse(Get(name), out var v) ? v : fallback;

  public double GetDouble(string name, double fallback)
    => double.TryParse(Get(name), System.Globalization.NumberStyles.Any,
        System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
}
