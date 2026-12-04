using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

public class AgentSubProjectDefaultsTests
{
  [Theory]
  [InlineData("FrontendSpecialist", "FrontEnd")]
  [InlineData("frontendspecialist", "FrontEnd")] // case-insensitive
  [InlineData("FRONTENDSPECIALIST", "FrontEnd")]
  [InlineData("TestAutomation", "UI-Automation")]
  [InlineData("testautomation", "UI-Automation")]
  public void GetSubProjectFor_KnownAgent_ReturnsDefault(string agent, string expected)
  {
    Assert.Equal(expected, AgentSubProjectDefaults.GetSubProjectFor(agent));
  }

  [Theory]
  [InlineData("ExpertDeveloper")]
  [InlineData("SystemsArchitect")]
  [InlineData("ProductOwner")]
  [InlineData("SomethingElse")]
  public void GetSubProjectFor_MultiTargetOrUnknown_ReturnsNull(string agent)
  {
    Assert.Null(AgentSubProjectDefaults.GetSubProjectFor(agent));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void GetSubProjectFor_NullOrWhitespace_ReturnsNull(string? agent)
  {
    Assert.Null(AgentSubProjectDefaults.GetSubProjectFor(agent!));
  }
}
