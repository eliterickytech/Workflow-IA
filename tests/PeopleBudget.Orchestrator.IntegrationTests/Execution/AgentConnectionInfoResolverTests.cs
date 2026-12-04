using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
namespace PeopleBudget.Orchestrator.IntegrationTests.Execution;

public class AgentConnectionInfoResolverTests
{
  [Fact]
  public void Resolve_WhenProviderBaseUrlIsAzure_UsesAzureProviderKindAndRequestModel()
  {
    var request = ExecutionRequestTestFactory.Create() with
    {
      LlmConfig = new ResolvedLlmConfig(
        "test-key",
        "gpt-4o",
        "https://example.openai.azure.com/",
        "integration-test")
    };

    var resolver = new AgentConnectionInfoResolver(Options.Create(new AgentFrameworkOptions()));

    var result = resolver.Resolve(request);

    Assert.Equal(AgentProviderKind.AzureOpenAI, result.ProviderKind);
    Assert.Equal("gpt-4o", result.Model);
    Assert.Equal("test-key", result.ApiKey);
    Assert.Equal("test-agent", result.AgentName);
  }

  [Fact]
  public void Resolve_WhenNoEndpointConfigured_UsesPublicOpenAIEndpoint()
  {
    var resolver = new AgentConnectionInfoResolver(Options.Create(new AgentFrameworkOptions()));

    var result = resolver.Resolve(ExecutionRequestTestFactory.Create());

    Assert.Equal(AgentProviderKind.OpenAI, result.ProviderKind);
    Assert.Equal("https://api.openai.com/v1/", result.Endpoint);
    Assert.Equal("system instructions", result.Instructions);
  }
}
