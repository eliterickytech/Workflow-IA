using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.IntegrationTests.Services;

public class KnowledgeAndWorkflowIntegrationTests
{
  [Fact]
  public void WorkflowExecution_ShouldKeepRepositoryActionsAsOperationalMemorySeed()
  {
    var execution = WorkflowExecution.Start(
      PeopleBudget.Orchestrator.Domain.ValueObjects.WorkflowId.CreateNew(),
      "SPRINT-4",
      "DRHINOVORC-TEST",
      "backend",
      ["management"]);
    var startedAt = DateTime.UtcNow.AddSeconds(-2);

    execution.AddActionResult(
      "repository.implement",
      "management",
      "Success",
      "Changed BudgetService.cs",
      null,
      startedAt,
      DateTime.UtcNow);
    execution.Complete();

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    var action = Assert.Single(execution.Actions);
    Assert.Equal("repository.implement", action.ActionType);
    Assert.Equal("management", action.Target);
  }
}
