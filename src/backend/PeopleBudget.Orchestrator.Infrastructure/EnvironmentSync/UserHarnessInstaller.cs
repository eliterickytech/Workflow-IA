using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

internal sealed class UserHarnessInstaller(string home, string? vsCodeUserDirectory,
  Func<string, string?>? environment = null)
{
  private const string Gateway = HarnessMcpConfigRenderer.GatewayName;
  private const string Begin = "# BEGIN Workflow AI MCP";
  private const string End = "# END Workflow AI MCP";
  private static readonly JsonSerializerOptions Formatting = new() { WriteIndented = true };
  private static readonly JsonDocumentOptions Jsonc = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

  private string ProviderDirectory(string key, string defaultDirectory)
  {
    var configured = environment?.Invoke(key);
    return !string.IsNullOrWhiteSpace(configured) && Path.IsPathFullyQualified(configured)
      ? configured : Path.Combine(home, defaultDirectory);
  }

  public async Task<IReadOnlyList<string>> InstallAsync(InstalledHarnessProfile profile,
    string publishedDirectory, UserHarnessCatalog catalog, IReadOnlyDictionary<string, string> catalogFiles, CancellationToken ct,
    string? workspaceRoot = null, Func<int, int, string, Task>? report = null,
    IReadOnlyList<(string Name, string Path)>? workspaceFolders = null)
  {
    var directory = InstalledHarnessProfile.DirectoryFor(home);
    Directory.CreateDirectory(directory);
    using var installLock = File.Open(Path.Combine(directory, "install.lock"), FileMode.OpenOrCreate,
      FileAccess.ReadWrite, FileShare.None);
    var backup = new UserHarnessBackup(directory);
    var dll = await InstallBundleAsync(directory, publishedDirectory, ct);
    var patches = new Dictionary<string, string>();
    var projectFiles = new Dictionary<string, string>(catalogFiles);
    var conflictingFolders = new HashSet<string>();

    void Json(string path, Action<JsonObject> apply, string? projectPath = null)
    {
      var absolute = Path.Combine(home, path);
      var current = ReadObject(absolute);
      var updated = (JsonObject)current.DeepClone();
      apply(updated);
      if (!JsonNode.DeepEquals(current, updated))
        patches.Add(absolute, updated.ToJsonString(Formatting) + "\n");
      if (projectPath is not null)
      {
        var generated = new JsonObject();
        apply(generated);
        projectFiles[projectPath] = generated.ToJsonString(Formatting) + "\n";
      }
    }

    void Mcp(string path, string key, string client, string? transport = null, Action<JsonObject>? configure = null, string? projectPath = null)
      => Json(path, settings =>
      {
        configure?.Invoke(settings);
        var existing = (settings[key] as JsonObject)?[Gateway];
        if (existing is not null && !IsManaged(existing))
        {
          var absolute = Path.Combine(home, path);
          var parent = Path.GetDirectoryName(absolute)!;
          if (!string.Equals(parent, home, StringComparison.OrdinalIgnoreCase))
            conflictingFolders.Add(parent);
        }
        MergeMcp(settings, key, client, dll, transport);
      }, projectPath);

    var codex = ProviderDirectory("CODEX_HOME", ".codex");
    var copilot = ProviderDirectory("COPILOT_HOME", ".copilot");
    var kiro = ProviderDirectory("KIRO_HOME", ".kiro");
    var claude = Path.Combine(home, ".claude");
    var gemini = Path.GetFullPath(Path.Combine(ProviderDirectory("GEMINI_CLI_HOME", "."), ".gemini"));
    Json(Path.Combine(codex, "hooks.json"), settings => MergeHooks(settings, HookTemplate(catalog, "codex", dll)), ".codex/hooks.json");
    var codexConfig = Path.Combine(codex, "config.toml");
    var codexText = File.Exists(codexConfig) ? File.ReadAllText(codexConfig) : "";
    var newCodexText = MergeCodexMcp(codexText, dll, out var codexConflict);
    if (codexConflict) conflictingFolders.Add(codex);
    if (newCodexText != codexText) patches.Add(codexConfig, newCodexText);
    projectFiles[".codex/config.toml"] = MergeCodexMcp("", dll, out _);
    Json(".claude/settings.json", settings => MergeHooks(settings, HookTemplate(catalog, "claude", dll)), ".claude/settings.json");
    Mcp(".claude.json", "mcpServers", "claude", "stdio");
    Mcp(Path.Combine(gemini, "settings.json"), "mcpServers", "gemini",
      configure: settings => MergeHooks(settings, HookTemplate(catalog, "gemini", dll)), projectPath: ".gemini/settings.json");
    Json(Path.Combine(copilot, "hooks/workflow-ai.json"), settings =>
    {
      settings["version"] ??= 1;
      MergeHooks(settings, HookTemplate(catalog, "copilot", dll));
    }, ".github/hooks/ma-hooks.json");
    Mcp(Path.Combine(copilot, "mcp-config.json"), "mcpServers", "copilot", "local");
    if (!string.IsNullOrWhiteSpace(vsCodeUserDirectory) && Directory.Exists(vsCodeUserDirectory))
      Mcp(Path.Combine(vsCodeUserDirectory, "mcp.json"), "servers", "copilot", "stdio");
    Mcp(Path.Combine(kiro, "settings/mcp.json"), "mcpServers", "kiro", projectPath: ".kiro/settings/mcp.json");

    Json(Path.Combine(kiro, "hooks/workflow-ai.json"), settings =>
    {
      var template = catalog.KiroHooks();
      var entries = template["hooks"]!.AsArray();
      foreach (var hook in entries)
      {
        var eventName = hook!["trigger"]!.GetValue<string>();
        hook["action"]!["command"] = Command(dll, "kiro", "kiro-event " + eventName);
      }
      settings["version"] = template["version"]!.DeepClone();
      settings["hooks"] = entries.DeepClone();
    }, ".kiro/hooks/workflow-ai.json");
    var steering = catalog.FileContent(".kiro/steering/workflow-ai.md");
    var steeringPath = Path.Combine(kiro, "steering", "workflow-ai.md");
    if (!File.Exists(steeringPath) || File.ReadAllText(steeringPath) != steering)
      patches.Add(steeringPath, steering);
    foreach (var (path, content) in KiroIdeWorkspace.Build(home, profile, dll, catalog, workspaceFolders))
      if (!File.Exists(path) || File.ReadAllText(path) != content)
        patches.Add(path, content);

    var manifest = JsonSerializer.Serialize(new
    {
      repository = profile.Repository,
      projectSlug = profile.ProjectSlug,
      gatewayUrl = profile.GatewayUrl
    }, Formatting);
    var total = patches.Count + projectFiles.Count + 1;
    var index = 0;
    Task ReportFile(string file) => report?.Invoke(++index, total, file) ?? Task.CompletedTask;
    if (report is not null) await report(index, total, "");
    foreach (var folder in conflictingFolders)
      await backup.CaptureDirectoryAsync(folder, ct);
    foreach (var path in patches.Keys)
      if (File.Exists(path)) await backup.CaptureFileAsync(path, ct);
    foreach (var (path, content) in patches)
    {
      await WriteAsync(path, content, ct);
      await ReportFile(Path.GetFileName(path));
    }
    var geminiHome = Path.GetDirectoryName(gemini)!;
    var agents = Path.Combine(home, ".agents", "skills");
    var geminiAgents = Path.Combine(geminiHome, ".agents", "skills");
    var skillTargets = new List<(string Source, string Target)>
    {
      (".claude/skills", Path.Combine(claude, "skills")),
      (".github/skills", Path.Combine(copilot, "skills")),
      (".kiro/skills", Path.Combine(kiro, "skills")),
      (".agents/skills", agents),
      (".gemini/skills", Path.Combine(gemini, "skills"))
    };
    var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    if (!string.Equals(agents, geminiAgents, comparison))
      skillTargets.Add((".agents/skills", geminiAgents));
    await new UserHarnessProjectFiles(directory).InstallAsync(profile.ProjectSlug, projectFiles, skillTargets, claude, copilot, backup, ct, ReportFile);
    await WriteAsync(InstalledHarnessProfile.FileFor(home), manifest, ct);
    if (workspaceRoot is not null)
    {
      await UserHarnessProjectFiles.RemoveWorkspaceSkillCopiesAsync(workspaceRoot, catalogFiles, backup, ct);
      await KiroIdeWorkspace.RemoveWorkspaceCopiesAsync(workspaceRoot, backup, ct);
    }
    await ReportFile("profile.json");
    return backup.Paths;
  }

  public async Task RemoveWorkspaceMcpAsync(string root, string gatewayUrl, CancellationToken ct)
  {
    foreach (var (relative, key) in new[]
    {
      (".vscode/mcp.json", "servers"), (".mcp.json", "mcpServers"), (".kiro/settings/mcp.json", "mcpServers")
    })
    {
      var path = Path.Combine(root, relative);
      if (!File.Exists(path)) continue;
      var config = ReadObject(path);
      if (config[key] is not JsonObject servers || !IsManaged(servers[Gateway])) continue;
      servers.Remove(Gateway);
      if (servers.Count == 0) config.Remove(key);
      if (config.Count == 0) File.Delete(path);
      else await WriteAsync(path, config.ToJsonString(Formatting) + "\n", ct);
    }

    var codex = Path.Combine(root, ".codex", "config.toml");
    if (File.Exists(codex)
        && File.ReadAllText(codex).Trim() == HarnessMcpConfigRenderer.RenderCodexToml(root, gatewayUrl).Trim())
      File.Delete(codex);
  }

  internal static string Command(string dll, string client, string action)
    => $"dotnet \"{dll.Replace("\\", "/", StringComparison.Ordinal)}\" global {client} {action}";

  private static JsonObject HookTemplate(UserHarnessCatalog catalog, string client, string dll)
  {
    var hooks = catalog.Hooks(client);
    foreach (var (eventName, entries) in hooks)
    foreach (var item in (JsonArray)entries!)
    {
      var group = (JsonObject)item!;
      if (group["hooks"] is JsonArray nested)
      {
        foreach (var hook in nested)
          hook!["command"] = Command(dll, client, eventName);
      }
      else
      {
        group["bash"] = Command(dll, client, eventName);
        group["powershell"] = Command(dll, client, eventName);
      }
    }
    return hooks;
  }

  private static void MergeHooks(JsonObject settings, JsonObject incoming)
  {
    var hooks = ObjectProperty(settings, "hooks");
    foreach (var (eventName, content) in incoming)
    {
      if (hooks[eventName] is null) hooks[eventName] = new JsonArray();
      var entries = hooks[eventName] as JsonArray ?? throw new InvalidDataException($"Hooks invalidos em {eventName}.");
      for (var index = entries.Count - 1; index >= 0; index--)
        if (IsManaged(entries[index])) entries.RemoveAt(index);
      foreach (var entry in (JsonArray)content!)
        entries.Add(entry!.DeepClone());
    }
  }

  private static void MergeMcp(JsonObject settings, string key, string client, string dll, string? transport = null)
  {
    var servers = ObjectProperty(settings, key);
    var server = new JsonObject
    {
      ["command"] = "dotnet",
      ["args"] = new JsonArray(dll, "global", client, "mcp-proxy")
    };
    if (transport is not null) server["type"] = transport;
    if (transport == "local") server["tools"] = new JsonArray("*");
    servers[Gateway] = server;
  }

  private static bool IsManaged(JsonNode? node)
  {
    if (node is JsonArray array) return array.Count > 0 && array.All(IsManaged);
    if (node is not JsonObject item) return false;
    if (item["hooks"] is JsonArray hooks) return IsManaged(hooks);
    if (item["args"] is JsonArray args && args.Count >= 2)
      return Path.GetFileName(args[0]?.ToString().Replace('\\', '/'))
        ?.Equals("ma-hooks.dll", StringComparison.OrdinalIgnoreCase) == true
        && args[1]?.ToString() is "global" or "mcp-proxy";
    return new[] { "command", "bash", "powershell" }.Any(key =>
      item[key]?.ToString().Contains("ma-hooks.dll", StringComparison.OrdinalIgnoreCase) == true);
  }

  private static string MergeCodexMcp(string current, string dll, out bool conflict)
  {
    conflict = false;
    var block = $"{Begin}\n[mcp_servers.{Gateway}]\ncommand = \"dotnet\"\n"
      + $"args = [{JsonSerializer.Serialize(dll)}, \"global\", \"codex\", \"mcp-proxy\"]\n{End}\n";
    var start = current.IndexOf(Begin, StringComparison.Ordinal);
    var finish = current.IndexOf(End, StringComparison.Ordinal);
    if (start >= 0 && finish > start)
      return current[..start] + block.TrimEnd('\n') + current[(finish + End.Length)..];
    if (start >= 0 || finish >= 0)
      throw new InvalidDataException("A entrada MCP peoplebudget do Codex precisa ser revisada na configuracao pessoal.");
    var gatewayTables = Regex.Matches(current,
      @"(?m)^[ \t]*\[\s*mcp_servers\s*\.\s*(?:peoplebudget|""peoplebudget""|'peoplebudget')(?:\s*\.[^\]\r\n]+)?\s*\][^\r\n]*(?:\r?\n|$)(?s:.*?)(?=^[ \t]*\[|\z)");
    conflict = gatewayTables.Count > 0;
    foreach (Match table in gatewayTables.Reverse())
      current = current.Remove(table.Index, table.Length);
    return current.Length == 0 ? block : current.TrimEnd('\r', '\n') + "\n\n" + block;
  }

  private static JsonObject ReadObject(string path)
    => !File.Exists(path) ? new() : JsonNode.Parse(File.ReadAllText(path), documentOptions: Jsonc) as JsonObject
      ?? throw new InvalidDataException($"Configuracao JSON invalida: {path}.");

  private static JsonObject ObjectProperty(JsonObject settings, string name)
  {
    settings[name] ??= new JsonObject();
    return settings[name] as JsonObject ?? throw new InvalidDataException($"Configuracao invalida em {name}.");
  }

  private static async Task<string> InstallBundleAsync(string directory, string source, CancellationToken ct)
  {
    foreach (var name in new[] { "ma-hooks.dll", "ma-hooks.deps.json", "ma-hooks.runtimeconfig.json" })
      if (!File.Exists(Path.Combine(source, name)))
        throw new FileNotFoundException($"Publique o ma-hooks antes da sincronizacao. Arquivo ausente: {name}.");

    var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();
    using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var artifacts = new List<(string Relative, byte[] Content)>();
    foreach (var file in files)
    {
      var relative = Path.GetRelativePath(source, file);
      var content = await File.ReadAllBytesAsync(file, ct);
      digest.AppendData(Encoding.UTF8.GetBytes(relative));
      digest.AppendData(SHA256.HashData(content));
      artifacts.Add((relative, content));
    }
    var target = Path.Combine(directory, "runtime", Convert.ToHexString(digest.GetHashAndReset())[..20]);
    var marker = Path.Combine(target, ".installed");
    if (!File.Exists(marker))
    {
      foreach (var (relative, content) in artifacts)
      {
        var path = Path.Combine(target, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, content, ct);
      }
      await WriteAsync(marker, "ok", ct);
    }
    return Path.Combine(target, "ma-hooks.dll");
  }

  private static async Task WriteAsync(string path, string content, CancellationToken ct)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
    try
    {
      await File.WriteAllTextAsync(temporary, content, ct);
      File.Move(temporary, path, overwrite: true);
    }
    finally
    {
      File.Delete(temporary);
    }
  }
}
