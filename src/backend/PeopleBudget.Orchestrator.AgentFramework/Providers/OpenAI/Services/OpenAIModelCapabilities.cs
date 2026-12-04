namespace PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;

internal static class OpenAIModelCapabilities
{
  public static bool RequiresResponses(string model)
    => model.Contains("codex", StringComparison.OrdinalIgnoreCase);

  public static bool SupportsTemperature(string model)
    => !model.StartsWith("gpt-5", StringComparison.OrdinalIgnoreCase)
       && !model.StartsWith("gpt-6", StringComparison.OrdinalIgnoreCase)
       && !model.StartsWith("o1", StringComparison.OrdinalIgnoreCase)
       && !model.StartsWith("o3", StringComparison.OrdinalIgnoreCase)
       && !model.StartsWith("o4", StringComparison.OrdinalIgnoreCase);
}
