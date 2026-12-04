using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;

// Fabrica compartilhada de dados de dominio para os testes de execucao.
// Constroi Agent/Workflow/Step reais (agregados nao mockaveis) casando as
// assinaturas ATUAIS pos-M106: Agent nao carrega mais role/model/temperature/
// maxTokens/llmProviderName — modelo e provider chegam via ResolvedLlmConfig
// (ModelName/ProviderName), resolvidos pelo LlmKeyResolver no runtime.
internal static class ExecutionTestFactory
{
  // createdBy virou Guid nas assinaturas atuais (Agent.Create/WorkflowAggregate.Create).
  private static readonly Guid CreatedBy = Guid.NewGuid();

  public static Agent CreateAgent(
    string name = "Test Agent",
    string description = "Agent used in unit tests",
    string? llmConfigurationModel = null)
  {
    var agent = Agent.Create(name, description, CreatedBy);

    // LlmConfiguration tem setter privado (populado na desserializacao);
    // usado para o ramo de fallback de modelo no connection resolver.
    if (llmConfigurationModel is not null)
    {
      typeof(Agent)
        .GetProperty(nameof(Agent.LlmConfiguration))!
        .SetValue(agent, new AgentLlmConfiguration { ModelName = llmConfigurationModel });
    }

    return agent;
  }

  public static AgentExecutionRequest CreateRequest(
    Agent? agent = null,
    ComposedPromptContext? composed = null,
    ResolvedLlmConfig? llmConfig = null,
    ExecutionWorkspaceInfo? workspace = null,
    Guid? activityId = null,
    Guid? executionId = null,
    int stepOrder = 1)
  {
    agent ??= CreateAgent();

    var workflow = WorkflowAggregate.Create(
      "Unit Workflow",
      "Workflow used by unit tests",
      EWorkflowType.Simple,
      EWorkflowContext.Backend,
      CreatedBy);
    workflow.AddStep(agent.Id, agent.Name, stepOrder);

    return new AgentExecutionRequest(
      agent,
      "DRHINOVORC-TEST",
      "Create a controlled implementation",
      new[] { "management" },
      workflow,
      workflow.Steps.Single(),
      composed ?? ComposedPromptContext.FromFlat("system instructions", "user request", 42),
      llmConfig ?? new ResolvedLlmConfig("test-key", "gpt-4o-mini", null, "unit-test"),
      workspace,
      ExecutionId: executionId,
      ActivityId: activityId);
  }
}
