using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Extracao tolerante do frontmatter YAML de uma memoria data/memory/&lt;name&gt;.md
/// (RIC-80). Le o bloco entre os '---' iniciais como pares "key: value" planos —
/// chaves aninhadas sob "metadata:" (node_type/type/originSessionId) tem nomes
/// unicos e caem no mesmo dicionario. Nao e um parser YAML geral; cobre o formato
/// das memorias do harness. So leitura: nunca reserializa (o Content canonico e o
/// arquivo inteiro).
/// </summary>
public sealed record MemoryFrontmatter(
  string? Description,
  EMemoryType Type,
  string? NodeType,
  string? OriginSessionId)
{
  public static MemoryFrontmatter Parse(string? content)
  {
    var map = ReadFrontmatterMap(content);
    map.TryGetValue("description", out var description);
    map.TryGetValue("node_type", out var nodeType);
    map.TryGetValue("originSessionId", out var originSessionId);
    map.TryGetValue("type", out var typeRaw);

    return new MemoryFrontmatter(
      NullIfEmpty(description),
      ParseType(typeRaw),
      NullIfEmpty(nodeType),
      NullIfEmpty(originSessionId));
  }

  /// <summary>Mapeia o metadata.type para <see cref="EMemoryType"/>; desconhecido -&gt; Project.</summary>
  public static EMemoryType ParseType(string? raw)
    => Enum.TryParse<EMemoryType>((raw ?? string.Empty).Trim(), ignoreCase: true, out var type)
      ? type
      : EMemoryType.Project;

  private static string? NullIfEmpty(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

  private static Dictionary<string, string> ReadFrontmatterMap(string? content)
  {
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    using var reader = new StringReader(content ?? string.Empty);

    var firstLine = reader.ReadLine();
    if (!string.Equals(firstLine?.Trim(), "---", StringComparison.Ordinal))
      return result;

    string? line;
    while ((line = reader.ReadLine()) != null)
    {
      if (string.Equals(line.Trim(), "---", StringComparison.Ordinal))
        break;

      var separator = line.IndexOf(':');
      if (separator <= 0)
        continue;

      var key = line[..separator].Trim();
      var value = line[(separator + 1)..].Trim().Trim('"');
      if (!string.IsNullOrEmpty(key))
        result[key] = value;
    }

    return result;
  }
}
