using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

public class ExecutionAutomationSettingsTests
{
  [Fact]
  public void Defaults_MatchExpectedValues()
  {
    var settings = new ExecutionAutomationSettings();

    Assert.Equal("ExecutionAutomation", ExecutionAutomationSettings.SectionName);
    Assert.True(settings.EnableBuild);
    Assert.True(settings.EnableTests);
    Assert.True(settings.EnableImplementation);
    Assert.False(settings.EnableGitBranch);
    Assert.Equal(10, settings.BuildTimeoutMinutes);
    Assert.Equal(10, settings.TestTimeoutMinutes);
    Assert.Equal(5, settings.GitTimeoutMinutes);
    Assert.Equal(25, settings.MaxRepositoryContextFiles);
  }

  [Fact]
  public void Setters_RoundTrip()
  {
    var settings = new ExecutionAutomationSettings
    {
      EnableBuild = true,
      EnableTests = true,
      EnableImplementation = false,
      EnableGitBranch = false,
      BuildTimeoutMinutes = 1,
      TestTimeoutMinutes = 2,
      GitTimeoutMinutes = 3,
      MaxRepositoryContextFiles = 4
    };

    Assert.True(settings.EnableBuild);
    Assert.True(settings.EnableTests);
    Assert.False(settings.EnableImplementation);
    Assert.False(settings.EnableGitBranch);
    Assert.Equal(1, settings.BuildTimeoutMinutes);
    Assert.Equal(2, settings.TestTimeoutMinutes);
    Assert.Equal(3, settings.GitTimeoutMinutes);
    Assert.Equal(4, settings.MaxRepositoryContextFiles);
  }
}
