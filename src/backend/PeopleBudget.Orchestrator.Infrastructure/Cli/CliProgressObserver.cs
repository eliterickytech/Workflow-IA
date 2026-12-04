using System.Text;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>Extrai apenas categorias de ação. Conteudo, pensamento e parametros nunca sao publicados.</summary>
public sealed class CliProgressObserver(ExecutionProgressScope? progress, string cliTool)
{
  private readonly StringBuilder _line = new();
  private readonly HashSet<string> _toolIds = new(StringComparer.Ordinal);
  private bool _discardLine;
  private const int MaxLineLength = 256_000;

  public void Observe(string chunk)
  {
    if (progress is null || string.IsNullOrEmpty(chunk)) return;
    lock (_line)
    {
      progress.ObserveOutput();
      foreach (var character in chunk)
      {
        if (character == '\n')
        {
          if (!_discardLine) Parse(_line.ToString());
          _line.Clear();
          _discardLine = false;
        }
        else if (!_discardLine)
        {
          if (_line.Length < MaxLineLength) _line.Append(character);
          else { _line.Clear(); _discardLine = true; }
        }
      }
    }
  }

  private void Parse(string line)
  {
    try
    {
      using var document = JsonDocument.Parse(line);
      var root = document.RootElement;
      if (root.ValueKind != JsonValueKind.Object) return;
      var type = Text(root, "type");
      if (cliTool.Equals("claude", StringComparison.OrdinalIgnoreCase)
        && type == "assistant" && root.TryGetProperty("message", out var message)
        && message.ValueKind == JsonValueKind.Object && message.TryGetProperty("content", out var content)
        && content.ValueKind == JsonValueKind.Array)
      {
        progress!.ObserveResponse();
        progress!.SetPhase("Executing");
        foreach (var block in content.EnumerateArray())
          if (Text(block, "type") == "tool_use") Tool(Text(block, "id"), Text(block, "name"));
      }
      else if (cliTool.Equals("kiro", StringComparison.OrdinalIgnoreCase) && type == "sessionUpdate"
        && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
        && data.TryGetProperty("update", out var update) && update.ValueKind == JsonValueKind.Object)
      {
        if (Text(update, "sessionUpdate") == "tool_call")
        {
          progress!.SetPhase("Executing");
          Tool(Text(update, "toolCallId"), Text(update, "kind"));
        }
        else if (Text(update, "sessionUpdate") == "agent_message_chunk") progress!.SetPhase("Executing");
      }
      else if (cliTool.Equals("gemini", StringComparison.OrdinalIgnoreCase) && type == "tool_use")
      {
        progress!.SetPhase("Executing");
        Tool(Text(root, "tool_id"), Text(root, "tool_name"));
      }
      else if (cliTool.Equals("gemini", StringComparison.OrdinalIgnoreCase)
        && type == "message" && Text(root, "role") == "assistant")
      {
        progress!.ObserveResponse();
        progress.SetPhase("Executing");
      }
    }
    catch (JsonException) { }
  }

  private void Tool(string? id, string? name)
  {
    if (id is null || _toolIds.Count >= 4096 || !_toolIds.Add(id)) return;
    var action = name?.ToLowerInvariant() switch {
      "read" or "read_file" => "Lendo arquivo",
      "edit" or "write" or "replace" or "write_file" => "Alterando arquivo",
      "grep" or "glob" or "search_file_content" or "list_directory" => "Pesquisando arquivos",
      "bash" or "run_shell_command" => "Executando comando",
      _ => "Chamando ferramenta"
    };
    progress!.ObserveOutput(action, toolCall: true);
  }

  private static string? Text(JsonElement element, string key)
    => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var value)
      && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
