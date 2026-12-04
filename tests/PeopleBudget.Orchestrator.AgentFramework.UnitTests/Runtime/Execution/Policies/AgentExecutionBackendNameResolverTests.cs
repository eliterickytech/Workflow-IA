using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Policies;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Policies;

// O resolver le o nome do provider de LlmConfig.ProviderName (M106: resolvido
// pelo FK agent.LlmProviderId no LlmKeyResolver) — o campo denormalizado
// agent.LlmProviderName nao existe mais no aggregate.
public class AgentExecutionBackendNameResolverTests
{
  private static ResolvedLlmConfig ConfigWithProvider(
    string? providerName, string? baseUrl = null)
    => new("test-key", "gpt-4o-mini", baseUrl, "unit-test", providerName);

  [Theory]
  [InlineData("anthropic", "claude-cli")]
  [InlineData("claude", "claude-cli")]
  [InlineData("openai", "codex-cli")]
  [InlineData("codex", "codex-cli")]
  [InlineData("google", "gemini-cli")]
  [InlineData("gemini", "gemini-cli")]
  [InlineData("github", "copilot-cli")]
  [InlineData("copilot", "copilot-cli")]
  public void Resolve_MapsProviderNameToCliBackend(string providerName, string expected)
  {
    var resolver = new AgentExecutionBackendNameResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: ConfigWithProvider(providerName));

    var result = resolver.Resolve(request);

    Assert.Equal(expected, result);
  }

  [Fact]
  public void Resolve_ProviderNameIsTrimmedAndLowercased()
  {
    var resolver = new AgentExecutionBackendNameResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: ConfigWithProvider("  ANTHROPIC  "));

    var result = resolver.Resolve(request);

    Assert.Equal("claude-cli", result);
  }

  [Fact]
  public void Resolve_UnknownProviderAndNoBaseUrl_ReturnsMafBackend()
  {
    var resolver = new AgentExecutionBackendNameResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: ConfigWithProvider("mystery"));

    var result = resolver.Resolve(request);

    Assert.Equal("microsoft-agents-openai", result);
  }

  [Fact]
  public void Resolve_NullProviderAndWhitespaceBaseUrl_ReturnsMafBackend()
  {
    var resolver = new AgentExecutionBackendNameResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: ConfigWithProvider(providerName: null, baseUrl: "   "));

    var result = resolver.Resolve(request);

    Assert.Equal("microsoft-agents-openai", result);
  }

  [Fact]
  public void Resolve_AzureBaseUrl_ReturnsAzureOpenAi()
  {
    var resolver = new AgentExecutionBackendNameResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: ConfigWithProvider(providerName: null, baseUrl: "https://x.OPENAI.AZURE.COM/"));

    var result = resolver.Resolve(request);

    Assert.Equal("azure-openai", result);
  }

  [Fact]
  public void Resolve_NonAzureBaseUrl_ReturnsOpenAi()
  {
    var resolver = new AgentExecutionBackendNameResolver();
    var request = ExecutionTestFactory.CreateRequest(
      llmConfig: ConfigWithProvider(providerName: null, baseUrl: "https://api.openai.com/v1/"));

    var result = resolver.Resolve(request);

    Assert.Equal("openai", result);
  }
}
