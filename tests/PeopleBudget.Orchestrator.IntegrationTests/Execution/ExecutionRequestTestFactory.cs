using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.IntegrationTests.Execution;

internal static class ExecutionRequestTestFactory
{
  public static AgentExecutionRequest Create()
  {
    var agent = Agent.Create(
      "Test Agent",
      "Agent used in integration tests",
      Guid.NewGuid());

    var workflow = Workflow.Create(
      "Integration Workflow",
      "Workflow used by integration tests",
      EWorkflowType.Simple,
      EWorkflowContext.Backend,
      Guid.NewGuid(),
      useRAG: false,
      enableCheckpoints: false);
    workflow.AddStep(agent.Id, agent.Name, 1);

    return new AgentExecutionRequest(
      agent,
      "DRHINOVORC-TEST",
      "Create a controlled implementation",
      ["management"],
      workflow,
      workflow.Steps.Single(),
      ComposedPromptContext.FromFlat("system instructions", "user request", 42),
      new ResolvedLlmConfig("test-key", "gpt-4o-mini", null, "integration-test"),
      Workspace: null);
  }
}
