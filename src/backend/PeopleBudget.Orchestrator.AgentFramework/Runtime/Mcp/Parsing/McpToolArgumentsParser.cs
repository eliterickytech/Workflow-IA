using System.Text.Json;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp.Parsing;

public static class McpToolArgumentsParser
{
  public static Dictionary<string, object> Parse(string? argumentsJson)
  {
    if (string.IsNullOrWhiteSpace(argumentsJson))
      return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

    using var document = JsonDocument.Parse(argumentsJson);
    if (document.RootElement.ValueKind != JsonValueKind.Object)
      throw new InvalidOperationException("Tool arguments must be a JSON object.");

    var parameters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    foreach (var property in document.RootElement.EnumerateObject())
      parameters[property.Name] = ConvertValue(property.Value);

    return parameters;
  }

  /// <summary>
  /// Converte um <see cref="JsonElement"/> ao tipo CLR esperado pelo <c>IMCPClient</c>
  /// (string/long/double/bool/List/Dictionary; nulo vira string vazia). Reusado pelo
  /// caminho de argumentos ja estruturados (schema nativo) alem do parse de JSON cru.
  /// </summary>
  public static object ConvertValue(JsonElement element)
  {
    return element.ValueKind switch
    {
      JsonValueKind.String => element.GetString() ?? string.Empty,
      JsonValueKind.Number => element.TryGetInt64(out var longValue) ? longValue : element.GetDouble(),
      JsonValueKind.True => true,
      JsonValueKind.False => false,
      JsonValueKind.Array => element.EnumerateArray().Select(ConvertValue).ToList(),
      JsonValueKind.Object => element.EnumerateObject().ToDictionary(item => item.Name, item => ConvertValue(item.Value), StringComparer.OrdinalIgnoreCase),
      JsonValueKind.Null => string.Empty,
      _ => element.ToString()
    };
  }
}
