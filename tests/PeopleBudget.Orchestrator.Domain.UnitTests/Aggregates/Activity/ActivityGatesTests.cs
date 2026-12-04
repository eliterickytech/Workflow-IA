using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Activity;

/// <summary>
/// RIC-176 (ADR-001 secao 7): os 3 gates de limpeza vivem na Activity (1x por
/// atividade) e o rastro fisico da projecao vive em ActivitySubProjectRef (1x por
/// subprojeto). A limpeza exige os TRES gates e lanca listando o que falta.
/// </summary>
public class ActivityGatesTests
{
  private static readonly Guid Actor = Guid.NewGuid();
  private static readonly Guid SubProjectId = Guid.NewGuid();

  private static ActivityAggregate NewActivity()
    => ActivityAggregate.Create(
      "RIC-176", "Unificar sync", "d", "s", WorkflowId.CreateNew(),
      Guid.NewGuid(), new[] { SubProjectId }, Actor, 5m);

  [Fact]
  public void Gates_StartClosed_AndMarkIndividually()
  {
    var activity = NewActivity();

    Assert.False(activity.CodeInPr);
    Assert.False(activity.ArtifactsSynced);
    Assert.False(activity.RagIndexed);

    activity.MarkCodeInPr(Actor);
    activity.MarkArtifactsSynced(Actor);
    activity.MarkRagIndexed(Actor);

    Assert.True(activity.CodeInPr);
    Assert.True(activity.ArtifactsSynced);
    Assert.True(activity.RagIndexed);
    Assert.Equal(Actor, activity.UpdatedBy);
  }

  [Fact]
  public void MarkMaterialized_TracksPathOnRef()
  {
    var activity = NewActivity();

    activity.MarkSubProjectMaterialized(SubProjectId, @"C:\repos\ui", Actor);

    var reference = Assert.Single(activity.SubProjectRefs);
    Assert.Equal(@"C:\repos\ui", reference.MaterializedPath);
    Assert.Null(reference.CleanedAt);
  }

  [Fact]
  public void MarkMaterialized_UndeclaredSubProject_Throws()
  {
    var activity = NewActivity();

    var ex = Assert.Throws<InvalidOperationException>(
      () => activity.MarkSubProjectMaterialized(Guid.NewGuid(), @"C:\x", Actor));
    Assert.Contains("IMPACTO", ex.Message);
  }

  [Fact]
  public void Clean_WithMissingGates_ThrowsListingThem()
  {
    var activity = NewActivity();
    activity.MarkSubProjectMaterialized(SubProjectId, @"C:\repos\ui", Actor);
    activity.MarkCodeInPr(Actor);

    var ex = Assert.Throws<InvalidOperationException>(
      () => activity.MarkSubProjectCleaned(SubProjectId, Actor));

    Assert.Contains("artefatos sincronizados", ex.Message);
    Assert.Contains("RAG indexado", ex.Message);
    Assert.DoesNotContain("codigo no PR", ex.Message);
  }

  [Fact]
  public void Clean_WithAllGates_SetsCleanedAt()
  {
    var activity = NewActivity();
    activity.MarkSubProjectMaterialized(SubProjectId, @"C:\repos\ui", Actor);
    activity.MarkCodeInPr(Actor);
    activity.MarkArtifactsSynced(Actor);
    activity.MarkRagIndexed(Actor);

    activity.MarkSubProjectCleaned(SubProjectId, Actor);

    Assert.NotNull(Assert.Single(activity.SubProjectRefs).CleanedAt);
  }

  [Fact]
  public void Rematerialize_AfterClean_ResetsCleanedAt()
  {
    var activity = NewActivity();
    activity.MarkSubProjectMaterialized(SubProjectId, @"C:\repos\ui", Actor);
    activity.MarkCodeInPr(Actor);
    activity.MarkArtifactsSynced(Actor);
    activity.MarkRagIndexed(Actor);
    activity.MarkSubProjectCleaned(SubProjectId, Actor);

    activity.MarkSubProjectMaterialized(SubProjectId, @"C:\repos\ui", Actor);

    Assert.Null(Assert.Single(activity.SubProjectRefs).CleanedAt);
  }
}
