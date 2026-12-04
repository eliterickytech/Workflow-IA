using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Shared.Hooks;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.State;

public class ExecutionFromEnvironmentTests
{
  [Fact]
  public void PortalApiTools_HaveExecutionContextWithoutChangingGlobalState()
  {
    var first = Guid.NewGuid();
    var second = Guid.NewGuid();
    var home = Path.Combine(Path.GetTempPath(), "missing-api-state-" + Guid.NewGuid().ToString("N"));
    PeopleBudgetHomeState State(Guid execution, string issue) => new(homeDirectory: home, environment: key => key switch
    {
      CliExecutionRole.ExecutionEnvVar => execution.ToString(),
      CliExecutionRole.IssueEnvVar => issue,
      CliExecutionRole.AgentEnvVar => "ExpertDeveloper",
      _ => null
    });
    var a = State(first, "TEST-1");
    var b = State(second, "TEST-2");
    Assert.True(a.HasActiveExecution);
    Assert.True(b.HasActiveExecution);
    Assert.Equal(first.ToString(), a.ExecutionId);
    Assert.Equal(second.ToString(), b.ExecutionId);
    Assert.Equal("TEST-1", a.ActiveIssue);
    Assert.Equal("TEST-2", b.ActiveIssue);
    Assert.Equal("ExpertDeveloper", a.ActiveAgent);
    Assert.False(Directory.Exists(home));
  }
}
