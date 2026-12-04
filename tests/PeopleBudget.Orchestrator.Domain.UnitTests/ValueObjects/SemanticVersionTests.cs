using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.ValueObjects;

public class SemanticVersionTests
{
  [Fact]
  public void Initial_Is_1_0_0()
  {
    var sut = SemanticVersion.Initial;

    Assert.Equal(1, sut.Major);
    Assert.Equal(0, sut.Minor);
    Assert.Equal(0, sut.Patch);
  }

  [Fact]
  public void Increment_BumpsPatchOnly()
  {
    var sut = SemanticVersion.Initial.Increment();

    Assert.Equal(1, sut.Major);
    Assert.Equal(0, sut.Minor);
    Assert.Equal(1, sut.Patch);
  }

  [Fact]
  public void Increment_IsImmutable()
  {
    var initial = SemanticVersion.Initial;

    _ = initial.Increment();

    Assert.Equal(0, initial.Patch);
  }

  [Fact]
  public void ToString_UsesDottedFormat()
  {
    Assert.Equal("2.5.9", new SemanticVersion(2, 5, 9).ToString());
  }
}
