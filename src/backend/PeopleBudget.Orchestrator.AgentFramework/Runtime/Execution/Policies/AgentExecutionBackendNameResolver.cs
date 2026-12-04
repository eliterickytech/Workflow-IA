using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Policies;

public class AgentExecutionBackendNameResolver : IAgentExecutionBackendNameResolver
{
  public string Resolve(AgentExecutionRequest request)
  {
    var providerName = request.LlmConfig.ProviderName?.Trim().ToLowerInvariant();
    var cliBackend = providerName switch
    {
      "anthropic" or "claude"  => "claude-cli",
      "openai" or "codex"      => "codex-cli",
      "google" or "gemini"     => "gemini-cli",
      "github" or "copilot"    => "copilot-cli",
      "kiro" or "kiro-cli"     => "kiro-cli",
      _ => null
    };
    if (cliBackend != null) return cliBackend;

    var providerBaseUrl = request.LlmConfig.ProviderBaseUrl;
    if (string.IsNullOrWhiteSpace(providerBaseUrl))
      return "microsoft-agents-openai";

    return providerBaseUrl.Contains("openai.azure.com", StringComparison.OrdinalIgnoreCase)
      ? "azure-openai"
      : "openai";
  }
}
