using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Activity;

public class ActivityTests
{
  private static ActivityAggregate NewActivity(IEnumerable<Guid>? subs = null)
    => ActivityAggregate.Create("DRH-1", "Titulo", "desc", "sprint1", WorkflowId.CreateNew(), Guid.NewGuid(), subs, Guid.NewGuid(), 5m);

  [Fact]
  public void Create_SetsAndTrimsFields()
  {
    var workflowId = WorkflowId.CreateNew();
    var projectId = Guid.NewGuid();
    var createdBy = Guid.NewGuid();

    var sut = ActivityAggregate.Create("  DRH-9  ", "  Titulo  ", "  desc  ", "  sprint2  ", workflowId, projectId, null, createdBy, 8m);

    Assert.Equal("DRH-9", sut.Code);
    Assert.Equal("Titulo", sut.Title);
    Assert.Equal("desc", sut.Description);
    Assert.Equal("sprint2", sut.Sprint);
    Assert.Equal(workflowId, sut.WorkflowId);
    Assert.Equal(projectId, sut.ProjectId);
    Assert.Equal(createdBy, sut.CreatedBy);
    Assert.Equal(8m, sut.Estimate);
    Assert.True(sut.IsActive);
    Assert.NotEqual(default, sut.CreatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Empty(sut.SubProjectIds);
    Assert.Null(sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
    Assert.Null(sut.LastExecutionId);
  }

  [Fact]
  public void Create_WithNullDescriptionAndSprint_DefaultsToEmpty()
  {
    var sut = ActivityAggregate.Create("c", "t", null!, null!, WorkflowId.CreateNew(), Guid.NewGuid(), null, Guid.NewGuid(), 1m);

    Assert.Equal(string.Empty, sut.Description);
    Assert.Equal(string.Empty, sut.Sprint);
  }

  [Fact]
  public void Create_DedupesAndDropsEmptySubProjectIds()
  {
    var g1 = Guid.NewGuid();
    var g2 = Guid.NewGuid();

    var sut = NewActivity(new[] { g1, g1, Guid.Empty, g2 });

    Assert.Equal(2, sut.SubProjectIds.Count);
    Assert.Contains(g1, sut.SubProjectIds);
    Assert.Contains(g2, sut.SubProjectIds);
    Assert.DoesNotContain(Guid.Empty, sut.SubProjectIds);
  }

  [Fact]
  public void Create_WithEmptyProjectId_Throws()
    => Assert.Throws<ArgumentException>(
      () => ActivityAggregate.Create("c", "t", "d", "s", WorkflowId.CreateNew(), Guid.Empty, null, Guid.NewGuid(), 1m));

  [Fact]
  public void Create_WithEmptyCreatedBy_Throws()
    => Assert.Throws<ArgumentException>(
      () => ActivityAggregate.Create("c", "t", "d", "s", WorkflowId.CreateNew(), Guid.NewGuid(), null, Guid.Empty, 1m));

  [Theory]
  [InlineData(0)]
  [InlineData(-3)]
  public void Create_WithNonPositiveEstimate_Throws(int estimate)
    => Assert.Throws<ArgumentException>(
      () => ActivityAggregate.Create("c", "t", "d", "s", WorkflowId.CreateNew(), Guid.NewGuid(), null, Guid.NewGuid(), estimate));

  [Fact]
  public void SetSubProjects_ReplacesAndSetsUpdatedMetadata()
  {
    var sut = NewActivity(new[] { Guid.NewGuid() });
    var updatedBy = Guid.NewGuid();
    var g1 = Guid.NewGuid();

    sut.SetSubProjects(new[] { g1, g1, Guid.Empty }, updatedBy);

    Assert.Single(sut.SubProjectIds);
    Assert.Contains(g1, sut.SubProjectIds);
    Assert.Equal(updatedBy, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void SetSubProjects_WithNull_ClearsCollection()
  {
    var sut = NewActivity(new[] { Guid.NewGuid(), Guid.NewGuid() });

    sut.SetSubProjects(null!, Guid.NewGuid());

    Assert.Empty(sut.SubProjectIds);
  }

  [Fact]
  public void UpdateInfo_UpdatesProvidedFieldsAndTrims()
  {
    var sut = NewActivity();
    var updatedBy = Guid.NewGuid();

    sut.UpdateInfo("  Novo  ", "  ND  ", "  NS  ", 9m, updatedBy);

    Assert.Equal("Novo", sut.Title);
    Assert.Equal("ND", sut.Description);
    Assert.Equal("NS", sut.Sprint);
    Assert.Equal(9m, sut.Estimate);
    Assert.Equal(updatedBy, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void UpdateInfo_WithNullOrWhitespace_KeepsExistingValues()
  {
    var sut = NewActivity();

    sut.UpdateInfo("   ", null, null, null, Guid.NewGuid());

    // titulo em branco e ignorado; descricao/sprint null mantem; estimate null mantem
    Assert.Equal("Titulo", sut.Title);
    Assert.Equal("desc", sut.Description);
    Assert.Equal("sprint1", sut.Sprint);
    Assert.Equal(5m, sut.Estimate);
  }

  [Fact]
  public void UpdateInfo_WithEmptyDescription_SetsEmpty()
  {
    var sut = NewActivity();

    sut.UpdateInfo(null, "", null, null, Guid.NewGuid());

    Assert.Equal(string.Empty, sut.Description);
  }

  [Fact]
  public void UpdateInfo_WithNonPositiveEstimate_Throws()
  {
    var sut = NewActivity();

    Assert.Throws<ArgumentException>(() => sut.UpdateInfo(null, null, null, 0m, Guid.NewGuid()));
  }

  [Fact]
  public void Deactivate_SetsInactiveAndUpdatedMetadata()
  {
    var sut = NewActivity();
    var updatedBy = Guid.NewGuid();

    sut.Deactivate(updatedBy);

    Assert.False(sut.IsActive);
    Assert.Equal(updatedBy, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void RegisterExecution_SetsDenormalizedFields()
  {
    var sut = NewActivity();
    var executionId = Guid.NewGuid();
    var executedBy = Guid.NewGuid();
    var started = DateTime.UtcNow.AddMinutes(-5);
    var completed = DateTime.UtcNow;

    sut.RegisterExecution(executionId, EExecutionStatus.Completed, started, completed, executedBy);

    Assert.Equal(executionId, sut.LastExecutionId);
    Assert.Equal(ExecutionStatusCatalog.CompletedId, sut.LastExecutionStatusId);
    Assert.Equal(started, sut.LastExecutionStartedAt);
    Assert.Equal(completed, sut.LastExecutionCompletedAt);
    Assert.Equal(executedBy, sut.LastExecutedBy);
  }

  [Fact]
  public void RegisterExecution_WithoutCompletion_AllowsNulls()
  {
    var sut = NewActivity();

    sut.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Running, DateTime.UtcNow, null, null);

    Assert.Equal(ExecutionStatusCatalog.RunningId, sut.LastExecutionStatusId);
    Assert.Null(sut.LastExecutionCompletedAt);
    Assert.Null(sut.LastExecutedBy);
  }
}
