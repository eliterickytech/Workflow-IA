using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Workflow;

public interface IWorkflowTrackingNativeToolFactory
{
  WorkflowTrackingNativeTools Create(
    AgentExecutionRequest request,
    ProvidedAgentTools sink);
}
