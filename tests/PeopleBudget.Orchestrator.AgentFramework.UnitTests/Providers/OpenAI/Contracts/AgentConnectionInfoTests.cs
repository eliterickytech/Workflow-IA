using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.OpenAI.Contracts;

public class AgentConnectionInfoTests
{
  private static AgentConnectionInfo Sample()
    => new(AgentProviderKind.OpenAI, "key", "https://api.openai.com/v1/", "gpt-4o",
      "agent-name", "description", "instructions");

  [Fact]
  public void Constructor_AssignsAllMembers()
  {
    var info = Sample();

    Assert.Equal(AgentProviderKind.OpenAI, info.ProviderKind);
    Assert.Equal("key", info.ApiKey);
    Assert.Equal("https://api.openai.com/v1/", info.Endpoint);
    Assert.Equal("gpt-4o", info.Model);
    Assert.Equal("agent-name", info.AgentName);
    Assert.Equal("description", info.Description);
    Assert.Equal("instructions", info.Instructions);
  }

  [Fact]
  public void ValueEquality_HoldsForIdenticalValues()
  {
    Assert.Equal(Sample(), Sample());
    Assert.Equal(Sample().GetHashCode(), Sample().GetHashCode());
  }

  [Fact]
  public void ValueEquality_FailsWhenAMemberDiffers()
  {
    var other = Sample() with { Model = "gpt-4o-mini" };

    Assert.NotEqual(Sample(), other);
  }

  [Fact]
  public void With_OverridesProviderKind()
  {
    var azure = Sample() with { ProviderKind = AgentProviderKind.AzureOpenAI };

    Assert.Equal(AgentProviderKind.AzureOpenAI, azure.ProviderKind);
    Assert.Equal("key", azure.ApiKey);
  }

  [Theory]
  [InlineData(AgentProviderKind.OpenAI, 0)]
  [InlineData(AgentProviderKind.AzureOpenAI, 1)]
  public void AgentProviderKind_HasStableUnderlyingValues(AgentProviderKind kind, int expected)
  {
    Assert.Equal(expected, (int)kind);
  }
}
