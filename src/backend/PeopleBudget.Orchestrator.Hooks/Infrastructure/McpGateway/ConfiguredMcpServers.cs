using System.Text.Json;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

/// <summary>
/// Nomes dos servidores MCP que o Copilot CLI carrega nesta maquina, fora o gateway.
///
/// <para>O Copilot nomeia a tool MCP como <c>servidor-tool</c>, sem prefixo que a separe das
/// ferramentas dele. Para reconhecer uma tool de fora do gateway e preciso saber quais
/// servidores existem: os embutidos da CLI e os da configuracao pessoal.</para>
/// </summary>
public static class ConfiguredMcpServers
{
  /// <summary>Servidores que o Copilot CLI traz embutidos.</summary>
  private static readonly string[] CopilotBuiltIn = ["github-mcp-server", "githubiq"];

  private static readonly JsonDocumentOptions Lenient = new()
  {
    CommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true
  };

  /// <summary>Embutidos mais os da configuracao pessoal do Copilot.</summary>
  /// <param name="userConfigPath">Caminho do <c>mcp-config.json</c>; nulo usa o da pasta pessoal.</param>
  public static IReadOnlyCollection<string> ForCopilot(string? userConfigPath = null)
  {
    var names = new HashSet<string>(CopilotBuiltIn, StringComparer.OrdinalIgnoreCase);

    var path = userConfigPath ?? Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".copilot", "mcp-config.json");

    try
    {
      if (File.Exists(path))
      {
        using var document = JsonDocument.Parse(File.ReadAllText(path), Lenient);
        if (document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("mcpServers", out var servers)
            && servers.ValueKind == JsonValueKind.Object)
        {
          foreach (var server in servers.EnumerateObject())
            names.Add(server.Name);
        }
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
    {
      return names;
    }

    return names;
  }
}
