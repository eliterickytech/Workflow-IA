using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class LlmChannelPolicyTests
{
  [Theory]
  [InlineData(true, false, null, ELlmChannel.ApiKey)]
  [InlineData(true, true, true, ELlmChannel.ApiKey)]
  [InlineData(true, false, false, ELlmChannel.ApiKey)]
  [InlineData(false, true, true, ELlmChannel.Cli)]
  [InlineData(false, true, false, ELlmChannel.None)]
  [InlineData(false, true, null, ELlmChannel.None)]
  [InlineData(false, false, true, ELlmChannel.None)]
  [InlineData(false, false, null, ELlmChannel.None)]
  public void Resolve_AppliesApiKeyThenCliPrecedence(
    bool hasApiKey, bool cliInstalled, bool? cliAuthenticated, ELlmChannel expected)
  {
    Assert.Equal(expected, LlmChannelPolicy.Resolve(hasApiKey, cliInstalled, cliAuthenticated));
  }
}
