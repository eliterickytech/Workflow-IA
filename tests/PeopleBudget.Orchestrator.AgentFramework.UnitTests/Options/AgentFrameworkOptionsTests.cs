using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Options;

public class AgentFrameworkOptionsTests
{
  [Fact]
  public void SectionName_IsAgentFramework()
  {
    Assert.Equal("AgentFramework", AgentFrameworkOptions.SectionName);
  }

  [Fact]
  public void Defaults_InitializeOpenAiProviderOptions()
  {
    var options = new AgentFrameworkOptions();

    Assert.NotNull(options.OpenAI);
    Assert.Equal("https://api.openai.com/v1/", options.OpenAI.Endpoint);
    Assert.Equal("gpt-4o-mini", options.OpenAI.Model);
    Assert.Equal("PeopleBudget-Orchestrator", options.OpenAI.DefaultAgentName);
    Assert.Equal(5, options.OpenAI.TimeoutMinutes);
    Assert.Equal(16384, options.OpenAI.MaxOutputTokensCap);
  }

  [Fact]
  public void Defaults_InitializeExecutionRouteOptions()
  {
    var options = new AgentFrameworkOptions();

    Assert.NotNull(options.ExecutionRoute);
    Assert.Equal(ExecutionRouteModes.Auto, options.ExecutionRoute.Mode);
    Assert.False(options.ExecutionRoute.PreferApiWhenTokenPresent);
    Assert.Equal(string.Empty, options.ExecutionRoute.DefaultCliTool);
    Assert.Equal(60, options.ExecutionRoute.CliTimeoutMinutes);
  }

  [Fact]
  public void Members_AreMutable()
  {
    var options = new AgentFrameworkOptions
    {
      OpenAI = new OpenAIProviderOptions
      {
        Endpoint = "https://x.openai.azure.com/",
        Model = "gpt-4o",
        DefaultAgentName = "custom-agent",
        TimeoutMinutes = 12,
        MaxOutputTokensCap = 4096
      }
    };

    Assert.Equal("https://x.openai.azure.com/", options.OpenAI.Endpoint);
    Assert.Equal("gpt-4o", options.OpenAI.Model);
    Assert.Equal("custom-agent", options.OpenAI.DefaultAgentName);
    Assert.Equal(12, options.OpenAI.TimeoutMinutes);
    Assert.Equal(4096, options.OpenAI.MaxOutputTokensCap);
  }
}
