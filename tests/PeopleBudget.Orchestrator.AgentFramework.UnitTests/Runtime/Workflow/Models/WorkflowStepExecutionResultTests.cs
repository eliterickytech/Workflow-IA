using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Models;

public class WorkflowStepExecutionResultTests
{
  [Fact]
  public void ExposesConstructorValues()
  {
    var result = new WorkflowStepExecutionResult("out", 5, 0.5m);

    Assert.Equal("out", result.Output);
    Assert.Equal(5, result.TokensUsed);
    Assert.Equal(0.5m, result.CostUsd);
  }

  [Fact]
  public void WithExpression_CreatesModifiedCopy()
  {
    var original = new WorkflowStepExecutionResult("out", 5, 0.5m);

    var modified = original with { TokensUsed = 9 };

    Assert.Equal(9, modified.TokensUsed);
    Assert.Equal(5, original.TokensUsed);
    Assert.Equal("out", modified.Output);
  }
}
