using System.Text.Json;

namespace PeopleBudget.Orchestrator.API.McpGateway;

/// <summary>Converte o JSON Schema textual anunciado pelo servidor de origem no
/// <see cref="JsonElement"/> exigido pelo protocolo. Schema ausente/invalido cai
/// no schema permissivo (objeto livre) — a validacao real acontece no servidor
/// de origem na invocacao.</summary>
public static class McpGatewaySchemaParser
{
  private const string PermissiveSchema = """{"type":"object"}""";

  public static JsonElement Parse(string? schemaJson)
  {
    if (!string.IsNullOrWhiteSpace(schemaJson))
    {
      try
      {
        using var document = JsonDocument.Parse(schemaJson);
        if (document.RootElement.ValueKind == JsonValueKind.Object)
          return document.RootElement.Clone();
      }
      catch (JsonException)
      {
      }
    }

    using var permissive = JsonDocument.Parse(PermissiveSchema);
    return permissive.RootElement.Clone();
  }
}
