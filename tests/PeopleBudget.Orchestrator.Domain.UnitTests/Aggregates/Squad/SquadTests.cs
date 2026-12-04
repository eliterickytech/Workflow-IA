using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Squad;

public class SquadTests
{
  [Fact]
  public void Create_SetsDefaultsTrimsAndLowercasesSlug()
  {
    var by = Guid.NewGuid();

    var sut = SquadAggregate.Create("  Plataforma  ", "  Plataforma-Core  ", "  time core  ", by);

    Assert.Equal("Plataforma", sut.Name);
    Assert.Equal("plataforma-core", sut.Slug);
    Assert.Equal("time core", sut.Description);
    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.CreatedBy);
    Assert.Null(sut.ProjectId);
    Assert.Null(sut.UpdatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
  }

  [Fact]
  public void Create_WithProjectId_KeepsIt()
  {
    var projectId = ProjectId.CreateNew();

    var sut = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid(), projectId);

    Assert.Equal(projectId, sut.ProjectId);
    Assert.Null(sut.Description);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankName_Throws(string? name)
  {
    Assert.Throws<ArgumentException>(() => SquadAggregate.Create(name!, "slug", null, Guid.NewGuid()));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankSlug_Throws(string? slug)
  {
    Assert.Throws<ArgumentException>(() => SquadAggregate.Create("Name", slug!, null, Guid.NewGuid()));
  }

  [Fact]
  public void Update_ReplacesFieldsAndStamps()
  {
    var sut = SquadAggregate.Create("Squad", "squad", "d", Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Update("  Renamed  ", "  nova desc  ", by);

    Assert.Equal("Renamed", sut.Name);
    Assert.Equal("nova desc", sut.Description);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Update_BlankName_PreservesExistingName()
  {
    var sut = SquadAggregate.Create("Original", "squad", null, Guid.NewGuid());

    sut.Update("   ", "desc", Guid.NewGuid());

    Assert.Equal("Original", sut.Name);
  }

  [Fact]
  public void Update_BlankDescription_SetsNull()
  {
    var sut = SquadAggregate.Create("Squad", "squad", "desc", Guid.NewGuid());

    sut.Update("Squad", "  ", Guid.NewGuid());

    Assert.Null(sut.Description);
  }

  [Fact]
  public void AssignProject_SetsProjectAndStamps()
  {
    var sut = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid());
    var projectId = ProjectId.CreateNew();
    var by = Guid.NewGuid();

    sut.AssignProject(projectId, by);

    Assert.Equal(projectId, sut.ProjectId);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void AssignProject_Null_MakesSquadGlobal()
  {
    var sut = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid(), ProjectId.CreateNew());

    sut.AssignProject(null, Guid.NewGuid());

    Assert.Null(sut.ProjectId);
  }

  [Fact]
  public void AssignProject_EmptyGuid_Throws()
  {
    var sut = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid());

    Assert.Throws<ArgumentException>(() => sut.AssignProject(new ProjectId(Guid.Empty), Guid.NewGuid()));
  }

  [Fact]
  public void Deactivate_SetsInactiveAndStamps()
  {
    var sut = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Deactivate(by);

    Assert.False(sut.IsActive);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Activate_SetsActiveAndStamps()
  {
    var sut = SquadAggregate.Create("Squad", "squad", null, Guid.NewGuid());
    sut.Deactivate(Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Activate(by);

    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }
}
