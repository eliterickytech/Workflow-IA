using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

public sealed class UserHarnessCatalog
{
  public const string TemplateName = "workflow-ai-user-harness";

  private readonly JsonObject _providers;
  private readonly JsonObject _files;

  internal static async Task<UserHarnessCatalog?> LoadAsync(IPromptTemplateRepository templates, CancellationToken ct)
  {
    var template = await templates.GetByNameAsync(TemplateName, ct);
    return template is { IsActive: true, ProjectId: null } ? new(template.Content) : null;
  }

  public UserHarnessCatalog(string content)
  {
    var root = JsonNode.Parse(content)?.AsObject()
      ?? throw new InvalidDataException("O catalogo do perfil global esta vazio.");
    _providers = Object(root, "providers");
    _files = Object(root, "files");
    foreach (var client in new[] { "codex", "claude", "gemini", "copilot" })
      _ = Hooks(client);
    _ = KiroHooks();
    foreach (var path in new[] { ".github/copilot-instructions.md", ".kiro/steering/workflow-ai.md", ".claude/launch.json" })
      _ = FileContent(path);
  }

  internal JsonObject Hooks(string client)
  {
    var hooks = Object(Object(_providers, client), "hooks");
    foreach (var (eventName, entries) in hooks)
    {
      if (!IsEventName(eventName) || entries is not JsonArray { Count: > 0 })
        throw new InvalidDataException($"Evento invalido no catalogo de hooks de {client}.");
    }
    return (JsonObject)hooks.DeepClone();
  }

  internal JsonObject KiroHooks()
  {
    var settings = Object(_providers, "kiro");
    if (settings.Count != 2 || settings["version"]?.GetValue<string>() != "v1" || settings["hooks"] is not JsonArray entries)
      throw new InvalidDataException("O catalogo do perfil global nao tem hooks do Kiro.");
    var expected = KiroHookConfigRenderer.Targets.Select(target => target.Event).ToHashSet(StringComparer.Ordinal);
    foreach (var entry in entries)
      if (entry is not JsonObject { Count: 5 } hook
          || hook["trigger"]?.GetValue<string>() is not { } trigger || !expected.Remove(trigger)
          || hook["name"]?.GetValue<string>() is not { Length: > 0 }
          || hook["description"]?.GetValue<string>() is null
          || hook["timeout"]?.GetValue<int>() is not (> 0 and <= 120)
          || hook["action"] is not JsonObject { Count: 1 } action
          || action["type"]?.GetValue<string>() != "command")
        throw new InvalidDataException("Evento invalido no catalogo de hooks do Kiro.");
    if (expected.Count > 0)
      throw new InvalidDataException("Ha eventos do Kiro ausentes no catalogo do perfil global.");
    return (JsonObject)settings.DeepClone();
  }

  internal string FileContent(string path)
    => _files[path]?.GetValue<string>() is { Length: > 0 } content
      ? content : throw new InvalidDataException($"Arquivo ausente no catalogo do perfil global: {path}.");

  internal IEnumerable<KeyValuePair<string, string>> Files()
    => _files.Select(file => new KeyValuePair<string, string>(file.Key, FileContent(file.Key)));

  private static JsonObject Object(JsonObject parent, string key)
    => parent[key] as JsonObject ?? throw new InvalidDataException($"Secao ausente no catalogo do perfil global: {key}.");

  private static bool IsEventName(string name)
    => name.Length > 0 && name.All(character => char.IsAsciiLetter(character) || character == '_');
}
