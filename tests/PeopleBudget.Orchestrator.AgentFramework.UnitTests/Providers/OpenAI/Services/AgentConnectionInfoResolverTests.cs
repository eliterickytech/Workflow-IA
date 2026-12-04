using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Services;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
// Alias por causa do sub-namespace "Options" sob AgentFramework que oculta
// a classe estatica Microsoft.Extensions.Options.Options.
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.OpenAI.Services;

public class AgentConnectionInfoResolverTests
{
  private static AgentConnectionInfoResolver CreateResolver(AgentFrameworkOptions? options = null)
    => new(MsOptions.Create(options ?? new AgentFrameworkOptions()));

  private static AgentFrameworkOptions OptionsWith(
    string? endpoint = null, string? model = null, string? defaultAgentName = null)
  {
    var options = new AgentFrameworkOptions();
    if (endpoint is not null) options.OpenAI.Endpoint = endpoint;
    if (model is not null) options.OpenAI.Model = model;
    if (defaultAgentName is not null) options.OpenAI.DefaultAgentName = defaultAgentName;
    return options;
  }

  [Fact]
  public void Resolve_AzureBaseUrl_TrimsEndpointAndUsesAzureKind()
  {
    var resolver = CreateResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig("azure-key", "gpt-4o", "  https://x.openai.azure.com/  ", "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal(AgentProviderKind.AzureOpenAI, result.ProviderKind);
    Assert.Equal("https://x.openai.azure.com/", result.Endpoint);
    Assert.Equal("gpt-4o", result.Model);
    Assert.Equal("azure-key", result.ApiKey);
    Assert.Equal("system instructions", result.Instructions);
  }

  [Fact]
  public void Resolve_NoBaseUrl_UsesConfiguredEndpointAndOpenAiKind()
  {
    var resolver = CreateResolver(OptionsWith(endpoint: "https://custom.example.com/"));
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig("key", "gpt-4o", null, "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal(AgentProviderKind.OpenAI, result.ProviderKind);
    Assert.Equal("https://custom.example.com/", result.Endpoint);
  }

  [Fact]
  public void Resolve_NoBaseUrlAndNoConfiguredEndpoint_UsesPublicOpenAiEndpoint()
  {
    var resolver = CreateResolver(OptionsWith(endpoint: string.Empty));
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig("key", "gpt-4o", null, "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal("https://api.openai.com/v1/", result.Endpoint);
    Assert.Equal(AgentProviderKind.OpenAI, result.ProviderKind);
  }

  [Fact]
  public void Resolve_Model_PrefersLlmConfigModelName()
  {
    var resolver = CreateResolver(OptionsWith(model: "gpt-4-turbo"));
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig("key", "gpt-5", null, "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal("gpt-5", result.Model);
  }

  [Fact]
  public void Resolve_Model_FallsBackToAgentLlmConfiguration()
  {
    var resolver = CreateResolver(OptionsWith(model: "gpt-4-turbo"));
    var agent = ExecutionTestFactory.CreateAgent(llmConfigurationModel: "o1-mini");
    var request = ExecutionTestFactory.CreateRequest(
      agent, llmConfig: new ResolvedLlmConfig("key", string.Empty, null, "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal("o1-mini", result.Model);
  }

  [Fact]
  public void Resolve_Model_FallsBackToConfiguredModel()
  {
    var resolver = CreateResolver(OptionsWith(model: "gpt-4-turbo"));
    var agent = ExecutionTestFactory.CreateAgent();
    var request = ExecutionTestFactory.CreateRequest(
      agent, llmConfig: new ResolvedLlmConfig("key", string.Empty, null, "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal("gpt-4-turbo", result.Model);
  }

  [Fact]
  public void Resolve_Model_NothingSet_FallsBackToHardcodedDefault()
  {
    // M106: modelo deixou de ser por-agente — sem LlmConfig.ModelName, sem
    // LlmConfiguration e sem options, o resolver cai no default hardcoded.
    var resolver = CreateResolver(OptionsWith(model: string.Empty));
    var agent = ExecutionTestFactory.CreateAgent();
    var request = ExecutionTestFactory.CreateRequest(
      agent, llmConfig: new ResolvedLlmConfig("key", string.Empty, null, "unit"));

    var result = resolver.Resolve(request);

    Assert.Equal("gpt-4o-mini", result.Model);
  }

  [Fact]
  public void Resolve_AgentName_SanitizesToKebabLowercase()
  {
    var resolver = CreateResolver();
    var request = ExecutionTestFactory.CreateRequest(
      ExecutionTestFactory.CreateAgent(name: "Test Agent"));

    var result = resolver.Resolve(request);

    Assert.Equal("test-agent", result.AgentName);
  }

  [Fact]
  public void Resolve_AgentName_EmptyName_UsesConfiguredDefaultAgentName()
  {
    var resolver = CreateResolver(OptionsWith(defaultAgentName: "PeopleBudget-Orchestrator"));
    var request = ExecutionTestFactory.CreateRequest(
      ExecutionTestFactory.CreateAgent(name: string.Empty));

    var result = resolver.Resolve(request);

    Assert.Equal("peoplebudget-orchestrator", result.AgentName);
  }

  [Fact]
  public void Resolve_AgentName_AllSymbols_FallsBackToDefaultSlug()
  {
    var resolver = CreateResolver();
    var request = ExecutionTestFactory.CreateRequest(
      ExecutionTestFactory.CreateAgent(name: "***"));

    var result = resolver.Resolve(request);

    Assert.Equal("peoplebudget-agent", result.AgentName);
  }

  [Fact]
  public void Resolve_AgentName_EmptyNameAndEmptyDefault_FallsBackToDefaultSlug()
  {
    var resolver = CreateResolver(OptionsWith(defaultAgentName: string.Empty));
    var request = ExecutionTestFactory.CreateRequest(
      ExecutionTestFactory.CreateAgent(name: string.Empty));

    var result = resolver.Resolve(request);

    Assert.Equal("peoplebudget-agent", result.AgentName);
  }

  [Fact]
  public void Resolve_Description_EmptyDescription_BuildsNameFallback()
  {
    // M106: Role saiu do aggregate — o fallback de descricao usa o Name do agente.
    var resolver = CreateResolver();
    var request = ExecutionTestFactory.CreateRequest(
      ExecutionTestFactory.CreateAgent(description: string.Empty));

    var result = resolver.Resolve(request);

    Assert.Equal("PeopleBudget agent Test Agent", result.Description);
  }

  [Fact]
  public void Resolve_Description_NonEmpty_UsesAgentDescription()
  {
    var resolver = CreateResolver();
    var request = ExecutionTestFactory.CreateRequest(
      ExecutionTestFactory.CreateAgent(description: "Custom description"));

    var result = resolver.Resolve(request);

    Assert.Equal("Custom description", result.Description);
  }
}
