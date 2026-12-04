using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp;

internal static class McpToolCallParser
{
  public static IReadOnlyList<MCPToolCallRequest> Parse(string output)
  {
    if (string.IsNullOrWhiteSpace(output))
      return Array.Empty<MCPToolCallRequest>();

    var matches = Regex.Matches(output, "```mcp-tool\\s*(.*?)```", RegexOptions.Singleline | RegexOptions.IgnoreCase);
    if (matches.Count == 0)
      return Array.Empty<MCPToolCallRequest>();

    var requests = new List<MCPToolCallRequest>();

    foreach (Match match in matches)
    {
      var json = match.Groups[1].Value.Trim();
      if (string.IsNullOrWhiteSpace(json))
        continue;

      using var document = JsonDocument.Parse(json);
      if (document.RootElement.ValueKind == JsonValueKind.Array)
      {
        foreach (var item in document.RootElement.EnumerateArray())
        {
          var request = ParseToolCall(item);
          if (request is not null)
            requests.Add(request);
        }
      }
      else
      {
        var request = ParseToolCall(document.RootElement);
        if (request is not null)
          requests.Add(request);
      }
    }

    return requests;
  }

  private static MCPToolCallRequest? ParseToolCall(JsonElement element)
  {
    if (!element.TryGetProperty("tool", out var toolElement) &&
        !element.TryGetProperty("toolName", out toolElement))
      return null;

    var toolName = toolElement.GetString();
    if (string.IsNullOrWhiteSpace(toolName))
      return null;

    var parameters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    if (element.TryGetProperty("arguments", out var argumentsElement) ||
        element.TryGetProperty("parameters", out argumentsElement))
    {
      foreach (var property in argumentsElement.EnumerateObject())
        parameters[property.Name] = ConvertJsonValue(property.Value);
    }

    return new MCPToolCallRequest(toolName, parameters);
  }

  private static object ConvertJsonValue(JsonElement element)
  {
    return element.ValueKind switch
    {
      JsonValueKind.String => element.GetString() ?? string.Empty,
      JsonValueKind.Number => element.TryGetInt64(out var longValue) ? longValue : element.GetDouble(),
      JsonValueKind.True => true,
      JsonValueKind.False => false,
      JsonValueKind.Array => element.EnumerateArray().Select(ConvertJsonValue).ToList(),
      JsonValueKind.Object => element.EnumerateObject().ToDictionary(item => item.Name, item => ConvertJsonValue(item.Value), StringComparer.OrdinalIgnoreCase),
      _ => element.ToString()
    };
  }
}
