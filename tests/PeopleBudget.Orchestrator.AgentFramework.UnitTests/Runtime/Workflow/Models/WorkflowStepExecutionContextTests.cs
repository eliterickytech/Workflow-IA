using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Models;

public class WorkflowStepExecutionContextTests
{
  [Fact]
  public void ExposesConstructorValues()
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    var agent = AgentAggregate.Create("Dev", "d", Guid.NewGuid());
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.FullGraph);
    var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew());
    var config = new ResolvedLlmConfig("k", "gpt-4o", null, "tier");
    var projects = new List<string> { "P1" };

    var context = new WorkflowStepExecutionContext(
      execution, agent, workflow, step, "act", "ctx", projects, "prev", config, null);

    Assert.Same(execution, context.Execution);
    Assert.Same(agent, context.Agent);
    Assert.Same(workflow, context.Workflow);
    Assert.Same(step, context.Step);
    Assert.Equal("act", context.Activity);
    Assert.Equal("ctx", context.ActivityContext);
    Assert.Same(projects, context.Projects);
    Assert.Equal("prev", context.PreviousOutput);
    Assert.Same(config, context.LlmConfig);
    Assert.Null(context.User);
  }
}
