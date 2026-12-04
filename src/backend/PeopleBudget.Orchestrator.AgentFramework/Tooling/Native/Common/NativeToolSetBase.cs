using System.Text.Json;

namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Common;

public abstract class NativeToolSetBase
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly ProvidedAgentTools _sink;

  protected NativeToolSetBase(ProvidedAgentTools sink)
  {
    _sink = sink;
  }

  protected async Task<string> ExecuteAsync(
    string toolName,
    string accessMode,
    Func<Task<object>> action)
  {
    var startedAt = DateTime.UtcNow;

    try
    {
      var result = await action();
      var output = Serialize(result);

      _sink.Record(new MCPToolResult(
        true,
        output,
        null,
        "native",
        toolName,
        accessMode,
        startedAt,
        DateTime.UtcNow,
        InvocationSource: "agent-native-csharp-tool"));

      return output;
    }
    catch (Exception ex)
    {
      _sink.Record(new MCPToolResult(
        false,
        string.Empty,
        ex.Message,
        "native",
        toolName,
        accessMode,
        startedAt,
        DateTime.UtcNow,
        InvocationSource: "agent-native-csharp-tool"));

      return ex.Message;
    }
  }

  protected virtual string Serialize(object result)
    => JsonSerializer.Serialize(result, JsonOptions);
}
