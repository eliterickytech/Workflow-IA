using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

public class WorkflowTests
{
  private static WorkflowAggregate NewWorkflow()
    => WorkflowAggregate.Create("Basic", "desc", default, default, Guid.NewGuid());

  [Fact]
  public void Create_SetsDefaults()
  {
    var by = Guid.NewGuid();

    var sut = WorkflowAggregate.Create("Basic", "desc", default, default, by);

    Assert.Equal("Basic", sut.Name);
    Assert.True(sut.IsActive);
    Assert.True(sut.UseRAG);
    Assert.True(sut.EnableCheckpoints);
    Assert.Equal(SemanticVersion.Initial, sut.Version);
    Assert.Equal(by, sut.CreatedBy);
    Assert.Empty(sut.Steps);
    Assert.False(sut.RequiresApproval);
  }

  [Fact]
  public void Create_WithFlagsDisabled_KeepsThem()
  {
    var sut = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid(), useRAG: false, enableCheckpoints: false);

    Assert.False(sut.UseRAG);
    Assert.False(sut.EnableCheckpoints);
  }

  [Fact]
  public void AddStep_AppendsStep()
  {
    var sut = NewWorkflow();

    sut.AddStep(AgentId.CreateNew(), "PO", order: 1);

    Assert.Single(sut.Steps);
    Assert.Equal("PO", sut.Steps.First().AgentName);
  }

  [Fact]
  public void AddStep_DuplicateOrder_Throws()
  {
    var sut = NewWorkflow();
    sut.AddStep(AgentId.CreateNew(), "PO", 1);

    var ex = Assert.Throws<DomainException>(() => sut.AddStep(AgentId.CreateNew(), "Dev", 1));
    Assert.Contains("order 1", ex.Message);
  }

  [Fact]
  public void RequiresApproval_IsTrue_WhenAnyStepRequiresApproval()
  {
    var sut = NewWorkflow();
    sut.AddStep(AgentId.CreateNew(), "PO", 1, requiresApproval: false);
    sut.AddStep(AgentId.CreateNew(), "Reviewer", 2, requiresApproval: true);

    Assert.True(sut.RequiresApproval);
  }

  [Fact]
  public void Update_ReplacesFieldsAndIncrementsVersion()
  {
    var sut = NewWorkflow();

    sut.Update("Renamed", "novo", useRAG: false, enableCheckpoints: false);

    Assert.Equal("Renamed", sut.Name);
    Assert.Equal("novo", sut.Description);
    Assert.False(sut.UseRAG);
    Assert.False(sut.EnableCheckpoints);
    Assert.Equal(1, sut.Version.Patch);
  }

  [Fact]
  public void Deactivate_SetsInactiveAndIncrementsVersion()
  {
    var sut = NewWorkflow();

    sut.Deactivate();

    Assert.False(sut.IsActive);
    Assert.Equal(1, sut.Version.Patch);
  }
}
