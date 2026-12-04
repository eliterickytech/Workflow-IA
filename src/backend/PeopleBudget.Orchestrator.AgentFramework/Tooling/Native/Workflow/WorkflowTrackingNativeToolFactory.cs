using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Workflow;

public class WorkflowTrackingNativeToolFactory : IWorkflowTrackingNativeToolFactory
{
  private readonly IMediator _mediator;

  public WorkflowTrackingNativeToolFactory(IMediator mediator)
  {
    _mediator = mediator;
  }

  public WorkflowTrackingNativeTools Create(
    AgentExecutionRequest request,
    ProvidedAgentTools sink)
    => new(_mediator, request, sink);
}
