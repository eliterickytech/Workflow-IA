using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Activity;

public class ActivitySubProjectRefTests
{
  [Fact]
  public void Create_SetsSubProjectIdAndNonEmptyId()
  {
    var subProjectId = Guid.NewGuid();

    var sut = ActivitySubProjectRef.Create(subProjectId);

    Assert.Equal(subProjectId, sut.SubProjectId);
    Assert.NotEqual(Guid.Empty, sut.Id);
  }

  [Fact]
  public void Create_ProducesDistinctIdsPerElement()
  {
    var subProjectId = Guid.NewGuid();

    var a = ActivitySubProjectRef.Create(subProjectId);
    var b = ActivitySubProjectRef.Create(subProjectId);

    Assert.NotEqual(a.Id, b.Id);
    Assert.Equal(a.SubProjectId, b.SubProjectId);
  }
}
