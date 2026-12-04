using MediatR;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Workflow;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Tooling.Native.Workflow;

public class WorkflowTrackingNativeToolFactoryTests
{
  private static AgentExecutionRequest BuildRequest()
  {
    var agent = AgentAggregate.Create("Dev", "d", Guid.NewGuid());
    var workflow = WorkflowAggregate.Create("wf", "d", EWorkflowType.Middle, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "A", 1);
    return new AgentExecutionRequest(
      agent, "activity", "context", new List<string> { "P1" }, workflow, workflow.Steps.First(),
      ComposedPromptContext.FromFlat("", "", 0), new ResolvedLlmConfig("k", "gpt-4o", null, "tier"),
      null, new UserId(Guid.NewGuid()), Guid.NewGuid());
  }

  private static ExecutionDto SampleDto() => new(
    "e1", "wf", "sprint", "activity", "Running", "ctx", new List<string>(), null,
    new List<ExecutionStepDto>(), new List<ExecutionActionDto>(), new List<ExecutionArtifactDto>(),
    0, 0m, DateTime.UtcNow, null, "00:00:00");

  [Fact]
  public async Task Create_WiresMediatorIntoToolSet()
  {
    var mediator = Substitute.For<IMediator>();
    mediator.Send(Arg.Any<GetExecutionQuery>(), Arg.Any<CancellationToken>()).Returns(SampleDto());
    var factory = new WorkflowTrackingNativeToolFactory(mediator);
    var sink = new ProvidedAgentTools();

    var tools = factory.Create(BuildRequest(), sink);
    await tools.GetExecutionAsync("e1");

    Assert.NotNull(tools);
    await mediator.Received(1).Send(Arg.Any<GetExecutionQuery>(), Arg.Any<CancellationToken>());
  }
}
