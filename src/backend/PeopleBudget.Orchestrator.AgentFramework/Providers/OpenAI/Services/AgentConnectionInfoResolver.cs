using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;

public class AgentConnectionInfoResolver : IAgentConnectionInfoResolver
{
  private readonly AgentFrameworkOptions _options;

  public AgentConnectionInfoResolver(IOptions<AgentFrameworkOptions> options)
  {
    _options = options.Value;
  }

  public AgentConnectionInfo Resolve(AgentExecutionRequest request)
  {
    var endpoint = ResolveEndpoint(request.LlmConfig.ProviderBaseUrl);
    var providerKind = ResolveProviderKind(endpoint);
    var model = ResolveModel(request);
    var agentName = ResolveAgentName(request);
    var description = string.IsNullOrWhiteSpace(request.Agent.Description)
      ? $"PeopleBudget agent {request.Agent.Name}"
      : request.Agent.Description;

    return new AgentConnectionInfo(
      providerKind,
      request.LlmConfig.ApiKey,
      endpoint,
      model,
      agentName,
      description,
      request.Composed.Instructions);
  }

  private string ResolveEndpoint(string? providerBaseUrl)
  {
    if (!string.IsNullOrWhiteSpace(providerBaseUrl))
      return providerBaseUrl.Trim();

    if (!string.IsNullOrWhiteSpace(_options.OpenAI.Endpoint))
      return _options.OpenAI.Endpoint.Trim();

    return "https://api.openai.com/v1/";
  }

  private static AgentProviderKind ResolveProviderKind(string endpoint)
  {
    return endpoint.Contains("openai.azure.com", StringComparison.OrdinalIgnoreCase)
      ? AgentProviderKind.AzureOpenAI
      : AgentProviderKind.OpenAI;
  }

  private string ResolveModel(AgentExecutionRequest request)
  {
    if (!string.IsNullOrWhiteSpace(request.LlmConfig.ModelName))
      return request.LlmConfig.ModelName;

    if (!string.IsNullOrWhiteSpace(request.Agent.LlmConfiguration?.ModelName))
      return request.Agent.LlmConfiguration.ModelName!;

    if (!string.IsNullOrWhiteSpace(_options.OpenAI.Model))
      return _options.OpenAI.Model;

    return "gpt-4o-mini";
  }

  private string ResolveAgentName(AgentExecutionRequest request)
  {
    var rawName = string.IsNullOrWhiteSpace(request.Agent.Name)
      ? _options.OpenAI.DefaultAgentName
      : request.Agent.Name;

    return SanitizeAgentName(rawName);
  }

  private static string SanitizeAgentName(string value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return "peoplebudget-agent";

    var sanitized = new string(value
      .Select(ch => char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-')
      .ToArray())
      .Trim('-');

    return string.IsNullOrWhiteSpace(sanitized)
      ? "peoplebudget-agent"
      : sanitized;
  }
}
