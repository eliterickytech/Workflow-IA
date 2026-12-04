using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>Hooks nativos do Kiro IDE/CLI V3, derivados pela API na sincronizacao do ambiente.</summary>
public static class KiroHookConfigRenderer
{
  public const string SessionStartPath = ".kiro/hooks/harness-session-start.json";
  public const string RetiredSessionStartPath = ".kiro/hooks/peoplebudget-session-start.json";

  public static IReadOnlyList<(string Path, string Event)> Targets { get; } =
  [
    (SessionStartPath, "SessionStart"),
    (".kiro/hooks/harness-user-prompt-submit.json", "UserPromptSubmit"),
    (".kiro/hooks/harness-pre-tool-use.json", "PreToolUse"),
    (".kiro/hooks/harness-post-tool-use.json", "PostToolUse"),
    (".kiro/hooks/harness-stop.json", "Stop")
  ];

  public static string RetiredContent => "{\"version\":\"v1\",\"hooks\":[]}\n";

  /// <summary>O Kiro executa a acao na raiz do projeto e entrega o evento original no stdin.</summary>
  internal static string Render(UserHarnessCatalog catalog, string eventName, string command)
  {
    var settings = catalog.KiroHooks();
    var hook = settings["hooks"]!.AsArray().Single(item => item!["trigger"]!.GetValue<string>() == eventName)!;
    hook["action"]!["command"] = command;
    settings["hooks"] = new JsonArray(hook.DeepClone());
    return settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
  }

  private static string WorkspaceCommand(string eventName)
    => "dotnet \".ai/hooks/bin/ma-hooks.dll\" kiro-event " + eventName;

  /// <summary>Somente a definicao gerenciada e aceita pelo perfil do Portal; hooks extras continuam sinalizados.</summary>
  public static bool IsManaged(string path)
  {
    var target = Targets.FirstOrDefault(t => string.Equals(Path.GetFileName(path), Path.GetFileName(t.Path), StringComparison.OrdinalIgnoreCase));
    try
    {
      if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject settings
          || settings.Count != 2 || settings["version"]?.GetValue<string>() != "v1"
          || settings["hooks"] is not JsonArray hooks)
        return false;

      if (target.Path is null)
        return hooks.Count == 0 && string.Equals(Path.GetFileName(path), Path.GetFileName(RetiredSessionStartPath),
          StringComparison.OrdinalIgnoreCase);

      return hooks.Count == 1 && hooks[0] is JsonObject hook && hook.Count == 5
        && hook["name"]?.GetValue<string>() is { Length: > 0 }
        && hook["description"]?.GetValue<string>() is not null
        && hook["trigger"]?.GetValue<string>() == target.Event
        && hook["timeout"]?.GetValue<int>() is > 0 and <= 120
        && hook["action"] is JsonObject { Count: 2 } action
        && action["type"]?.GetValue<string>() == "command"
        && action["command"]?.GetValue<string>() == WorkspaceCommand(target.Event);
    }
    catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
    {
      return false;
    }
  }
}
