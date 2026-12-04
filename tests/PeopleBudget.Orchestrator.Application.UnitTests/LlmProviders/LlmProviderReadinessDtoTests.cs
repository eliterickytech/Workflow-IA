using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

public class LlmProviderReadinessDtoTests
{
  private static LlmProviderReadinessDto Dto(bool apiKeyReady, bool cliInstalled, bool? cliAuthenticated)
    => new("p", "n", "N", "claude", apiKeyReady, cliInstalled, cliAuthenticated, null);

  [Fact]
  public void Channel_ApiKeyReady_ReturnsApiKey()
    => Assert.Equal("ApiKey", Dto(apiKeyReady: true, cliInstalled: true, cliAuthenticated: true).Channel);

  [Fact]
  public void Channel_NoKeyCliAuthenticated_ReturnsCli()
    => Assert.Equal("Cli", Dto(apiKeyReady: false, cliInstalled: true, cliAuthenticated: true).Channel);

  [Fact]
  public void Channel_NoKeyCliNotAuthenticated_ReturnsNone()
    => Assert.Equal("None", Dto(apiKeyReady: false, cliInstalled: true, cliAuthenticated: false).Channel);
}
