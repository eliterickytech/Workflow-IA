using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;

public class AgentExecutionRunOptionsFactory : IAgentExecutionRunOptionsFactory
{
  private readonly AgentFrameworkOptions _options;
  private readonly ILogger<AgentExecutionRunOptionsFactory> _logger;

  public AgentExecutionRunOptionsFactory(
    IOptions<AgentFrameworkOptions> options,
    ILogger<AgentExecutionRunOptionsFactory> logger)
  {
    _options = options.Value;
    _logger = logger;
  }

  public ChatClientAgentRunOptions Create(AgentExecutionRequest request)
  {
    var effectiveMaxTokens = Math.Max(1, _options.OpenAI.MaxOutputTokensCap);

    return new ChatClientAgentRunOptions(new ChatOptions
    {
      Instructions = request.Composed.Instructions,
      Temperature = OpenAIModelCapabilities.SupportsTemperature(request.LlmConfig.ModelName)
        ? (float)_options.OpenAI.DefaultTemperature : null,
      MaxOutputTokens = effectiveMaxTokens
    });
  }
}
