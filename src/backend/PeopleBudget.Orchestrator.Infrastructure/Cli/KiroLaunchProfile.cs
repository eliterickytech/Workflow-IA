using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>Perfil privado do Portal; nao modifica o cadastro pessoal nem grava credenciais.</summary>
public static class KiroLaunchProfile
{
  public static string AgentName => "multiagents-runtime-" + Path.GetFileName(HomeDirectory()).ToLowerInvariant();

  public static string HomeDirectory()
  {
    var scope = CliProviderLaunchScope.Current;
    var identity = scope?.SessionTag ?? "portal-smoke";
    var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..24];
    return Path.Combine(Path.GetTempPath(), "pb-kiro", fingerprint);
  }

  public static IReadOnlyDictionary<string, string> EnvironmentFor()
  {
    var home = HomeDirectory();
    var env = new Dictionary<string, string>(StringComparer.Ordinal)
    {
      ["KIRO_HOME"] = home,
      ["KIRO_LOG_LEVEL"] = "error",
      ["KIRO_API_KEY"] = CliProviderLaunchScope.Current?.Tool == "kiro"
        ? CliProviderLaunchScope.Current.ApiKey ?? string.Empty : string.Empty
    };
    return env;
  }

  public static string[] Prepare(string? gatewayConfigPath, object[]? hooks = null, string? workingDirectory = null)
  {
    var home = HomeDirectory();
    Directory.CreateDirectory(Path.Combine(home, "agents"));
    Directory.CreateDirectory(Path.Combine(home, "settings"));
    var servers = new Dictionary<string, JsonElement>();
    var runtimeHooks = new List<object>(hooks ?? []);
    if (gatewayConfigPath is not null)
    {
      using var config = JsonDocument.Parse(File.ReadAllText(gatewayConfigPath));
      if (config.RootElement.TryGetProperty("mcpServers", out var mcp)
        && mcp.TryGetProperty(McpGatewayService.HarnessEntryName, out var server))
      {
        servers[McpGatewayService.HarnessEntryName] = server.Clone();
        if (server.TryGetProperty("args", out var args) && args.ValueKind == JsonValueKind.Array
          && args.GetArrayLength() > 0 && args[0].ValueKind == JsonValueKind.String
          && args[0].GetString() is { } proxyPath && proxyPath.EndsWith("ma-hooks.dll", StringComparison.OrdinalIgnoreCase))
          foreach (var trigger in new[] { "PreToolUse", "PostToolUse" })
            runtimeHooks.Add(new { name = "portal-" + trigger, trigger, matcher = "*",
              action = new { type = "command", command = $"dotnet \"{proxyPath}\" {trigger}" }, timeout = 180 });
      }
    }
    if (workingDirectory is not null) ValidateWorkspace(workingDirectory, servers);
    var context = CliProviderLaunchScope.Current?.Resources;
    var cwd = workingDirectory ?? Environment.CurrentDirectory;
    var bundle = KiroResourceBundle.Write(home, cwd, context);
    CliProviderLaunchScope.Current?.SetPreparedContext(new(bundle.Fingerprint, bundle.ResourceManifest));
    var mcpTools = context?.AllowedTools is null
      ? new[] { McpGatewayService.HarnessEntryName + "/*" }
      : context.AllowedTools.Select(tool => McpGatewayService.HarnessEntryName + "/" + tool).ToArray();
    File.WriteAllText(Path.Combine(home, "settings", "mcp.json"),
      JsonSerializer.Serialize(new { mcpServers = servers }), new UTF8Encoding(false));
    var profile = new
    {
      name = AgentName,
      description = "Execucao governada pelo Portal multiagentes",
      tools = new[] { "read", "write", "shell", "disclose_context" }
        .Concat(mcpTools.Select(tool => "@" + (tool.EndsWith("/*", StringComparison.Ordinal) ? tool[..^2] : tool))).ToArray(),
      excludedTools = new[] { "introspect", "invoke_sub_agent", "createHook" },
      includeMcpJson = false,
      includePowers = false,
      resources = bundle.Resources,
      permissions = new { rules = new object[] {
        new { capability = "mcp", match = new[] { "*" }, exclude = mcpTools, effect = "deny" },
        new { capability = "mcp", match = mcpTools, effect = "allow" },
        new { capability = "skill", match = new[] { "*" }, exclude = (context?.Skills ?? []).Select(skill => skill.Name).ToArray(), effect = "deny" },
        new { capability = "skill", match = (context?.Skills ?? []).Select(skill => skill.Name).ToArray(), effect = "allow" },
        new { capability = "context", effect = "allow" },
        new { capability = "subagent", effect = "deny" },
        new { capability = "power", effect = "deny" }
      } },
      mcpServers = servers,
      hooks = runtimeHooks.ToArray(),
      prompt = "Siga o contrato do Portal recebido na instrucao. Aprovacoes de ferramentas nao autorizam handoffs ou outras etapas. Nao inicie workflows, specs ou subagentes nativos: o Portal controla planejamento, etapas e aprovacoes humanas."
    };
    var markdown = new StringBuilder("---\n");
    var profileElement = JsonSerializer.SerializeToElement(profile);
    foreach (var property in profileElement.EnumerateObject())
      if (property.Name != "prompt") markdown.Append(property.Name).Append(": ").Append(property.Value.GetRawText()).Append('\n');
    markdown.Append("---\n").Append(profile.prompt).Append('\n');
    File.WriteAllText(Path.Combine(home, "agents", AgentName + ".md"), markdown.ToString(), new UTF8Encoding(false));
    File.WriteAllText(Path.Combine(home, "settings", "cli.json"),
      "{\"chat.enableKnowledge\":false,\"chat.enableCodeIntelligence\":false,\"chat.disableInheritingDefaultResources\":true,\"chat.enableAutoAgentUpgrade\":false}", new UTF8Encoding(false));
    return ["--agent", AgentName, "--require-mcp-startup"];
  }

  /// <summary>V3 pode iniciar MCPs do workspace mesmo sem includeMcpJson; nao confiar so nessa flag.</summary>
  private static void ValidateWorkspace(string workingDirectory, IReadOnlyDictionary<string, JsonElement> expected)
  {
    var directory = new DirectoryInfo(Path.GetFullPath(workingDirectory));
    while (directory is not null)
    {
      var path = Path.Combine(directory.FullName, ".kiro", "settings", "mcp.json");
      if (File.Exists(path))
      {
        using var config = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (config.RootElement.TryGetProperty("mcpServers", out var servers) && servers.ValueKind == JsonValueKind.Object)
          foreach (var entry in servers.EnumerateObject())
          {
            if (entry.Value.ValueKind != JsonValueKind.Object)
              throw new InvalidOperationException("Configuracao MCP Kiro invalida no workspace. Nenhum processo foi iniciado.");
            if (entry.Value.TryGetProperty("disabled", out var disabled) && disabled.ValueKind == JsonValueKind.True) continue;
            if (!expected.TryGetValue(entry.Name, out var allowed) || !SameServer(entry.Value, allowed))
              throw new InvalidOperationException($"MCP Kiro fora do perfil do Portal no workspace: '{entry.Name}'. Sincronize a configuracao antes de executar; nenhum servidor externo foi iniciado.");
          }
      }
      var hooksDirectory = Path.Combine(directory.FullName, ".kiro", "hooks");
      if (Directory.Exists(hooksDirectory) && Directory.EnumerateFiles(hooksDirectory, "*.json")
        .Any(path => !KiroHookConfigRenderer.IsManaged(path)))
        throw new InvalidOperationException("Hooks Kiro adicionais encontrados no workspace. O Portal usa o perfil de hooks homologado; revise a configuracao antes de executar.");
      if (Directory.Exists(Path.Combine(directory.FullName, ".git")) || File.Exists(Path.Combine(directory.FullName, ".git"))) break;
      directory = directory.Parent;
    }
  }

  private static bool SameServer(JsonElement candidate, JsonElement allowed)
  {
    if (!candidate.TryGetProperty("command", out var command) || !allowed.TryGetProperty("command", out var expectedCommand)
      || command.ValueKind != JsonValueKind.String || expectedCommand.ValueKind != JsonValueKind.String
      || command.GetString() != expectedCommand.GetString()
      || !candidate.TryGetProperty("args", out var args) || !allowed.TryGetProperty("args", out var expectedArgs)
      || args.ValueKind != JsonValueKind.Array || expectedArgs.ValueKind != JsonValueKind.Array
      || args.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String)
      || expectedArgs.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String)
      || !args.EnumerateArray().Select(item => item.GetString()).SequenceEqual(expectedArgs.EnumerateArray().Select(item => item.GetString()))) return false;
    return !candidate.EnumerateObject().Any(property => property.Name is not ("command" or "args" or "type" or "disabled"));
  }
}
