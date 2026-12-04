namespace PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;

public enum AgentProviderKind
{
  OpenAI,
  AzureOpenAI
}

public sealed record AgentConnectionInfo(
  AgentProviderKind ProviderKind,
  string ApiKey,
  string Endpoint,
  string Model,
  string AgentName,
  string Description,
  string Instructions);
