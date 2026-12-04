using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Tooling.Native;

public class NativeToolServerNamesTests
{
  [Fact]
  public void Constants_HaveExpectedServerNames()
  {
    Assert.Equal("workflow-api", NativeToolServerNames.WorkflowApi);
    Assert.Equal("orchestrator-database", NativeToolServerNames.OrchestratorDatabase);
  }
}
