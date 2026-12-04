using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

// O construtor de WorkflowStep e `internal` (sem InternalsVisibleTo para o
// projeto de teste), logo os steps sao criados via Workflow.AddStep, que e o
// unico caminho publico. Isso exercita o construtor e todos os getters.
public class WorkflowStepTests
{
  private static WorkflowStep BuildStep(
    string agentName = "ProductOwner",
    int order = 1,
    bool requiresApproval = true,
    int timeoutMinutes = 45)
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), agentName, order, requiresApproval, timeoutMinutes);
    return workflow.Steps.First();
  }

  [Fact]
  public void Constructor_SetsProvidedProperties()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    var agentId = AgentId.CreateNew();

    workflow.AddStep(agentId, "SystemsArchitect", order: 2, requiresApproval: true, timeoutMinutes: 60);
    var sut = workflow.Steps.First();

    Assert.Equal(workflow.Id, sut.WorkflowId);
    Assert.Equal(agentId, sut.AgentId);
    Assert.Equal("SystemsArchitect", sut.AgentName);
    Assert.Equal(2, sut.Order);
    Assert.True(sut.RequiresApproval);
    Assert.Equal(60, sut.TimeoutMinutes);
    Assert.NotNull(sut.Id);
  }

  [Fact]
  public void Constructor_AppliesDefaultsForOptionalGraphProperties()
  {
    var sut = BuildStep();

    Assert.Equal(EStepType.Normal, sut.StepType);
    Assert.Null(sut.OutputArtifactPath);
    Assert.Null(sut.ConditionalField);
    Assert.Null(sut.NextStepIdOnSuccess);
    Assert.Null(sut.NextStepIdOnFailure);
    Assert.Equal(0, sut.MaxRetries);
  }

  [Fact]
  public void SetStepTransitions_ValidTargets_SetsEdgesById()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "A", order: 1);
    workflow.AddStep(AgentId.CreateNew(), "B", order: 2);
    workflow.AddStep(AgentId.CreateNew(), "C", order: 3);
    var steps = workflow.Steps.OrderBy(s => s.Order).ToList();

    workflow.SetStepTransitions(steps[0].Id, onSuccess: steps[2].Id, onFailure: steps[1].Id);

    Assert.Equal(steps[2].Id, steps[0].NextStepIdOnSuccess);
    Assert.Equal(steps[1].Id, steps[0].NextStepIdOnFailure);
  }

  [Fact]
  public void SetStepTransitions_UnknownStep_Throws()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "A", order: 1);

    Assert.Throws<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() =>
      workflow.SetStepTransitions(WorkflowStepId.CreateNew(), null, null));
  }

  [Fact]
  public void SetStepTransitions_TargetForaDoWorkflow_Throws()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "A", order: 1);
    var step = workflow.Steps.First();

    Assert.Throws<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(() =>
      workflow.SetStepTransitions(step.Id, onSuccess: WorkflowStepId.CreateNew(), onFailure: null));
  }

  [Fact]
  public void Constructor_NullAgentName_BecomesEmptyString()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());

    workflow.AddStep(AgentId.CreateNew(), null!, order: 1);
    var sut = workflow.Steps.First();

    Assert.Equal(string.Empty, sut.AgentName);
  }

  [Fact]
  public void AddStep_DefaultFlags_ProduceNonApprovalStepWithDefaultTimeout()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());

    workflow.AddStep(AgentId.CreateNew(), "Dev", order: 1);
    var sut = workflow.Steps.First();

    Assert.False(sut.RequiresApproval);
    Assert.Equal(30, sut.TimeoutMinutes);
  }
}
