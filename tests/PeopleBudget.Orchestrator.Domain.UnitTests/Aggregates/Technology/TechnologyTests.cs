using TechnologyAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Technology.Technology;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Technology;

public class TechnologyTests
{
  [Fact]
  public void Create_SetsDefaultsAndTrims()
  {
    var by = Guid.NewGuid();

    var sut = TechnologyAggregate.Create("  C#  ", "  linguagem  ", "  #512BD4  ", "  dotnet  ", by);

    Assert.Equal("C#", sut.Name);
    Assert.Equal("linguagem", sut.Description);
    Assert.Equal("#512BD4", sut.Color);
    Assert.Equal("dotnet", sut.Icon);
    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.CreatedBy);
    Assert.NotEqual(default(DateTime), sut.CreatedAt);
    Assert.Null(sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankName_Throws(string? name)
  {
    Assert.Throws<ArgumentException>(() => TechnologyAggregate.Create(name!, null, null, null, Guid.NewGuid()));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankOptionals_BecomeNull(string? blank)
  {
    var sut = TechnologyAggregate.Create("Tech", blank, blank, blank, Guid.NewGuid());

    Assert.Null(sut.Description);
    Assert.Null(sut.Color);
    Assert.Null(sut.Icon);
  }

  [Fact]
  public void Update_ReplacesFieldsAndStampsUpdatedBy()
  {
    var sut = TechnologyAggregate.Create("Tech", "d", "c", "i", Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Update("  Angular  ", "  front  ", "  #DD0031  ", "  ng  ", by);

    Assert.Equal("Angular", sut.Name);
    Assert.Equal("front", sut.Description);
    Assert.Equal("#DD0031", sut.Color);
    Assert.Equal("ng", sut.Icon);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Update_BlankName_PreservesExistingName()
  {
    var sut = TechnologyAggregate.Create("Original", null, null, null, Guid.NewGuid());

    sut.Update("   ", "d", null, null, Guid.NewGuid());

    Assert.Equal("Original", sut.Name);
  }

  [Fact]
  public void Update_BlankOptionals_SetNull()
  {
    var sut = TechnologyAggregate.Create("Tech", "d", "c", "i", Guid.NewGuid());

    sut.Update("Tech", "  ", "  ", "  ", Guid.NewGuid());

    Assert.Null(sut.Description);
    Assert.Null(sut.Color);
    Assert.Null(sut.Icon);
  }

  [Fact]
  public void Deactivate_SetsInactiveAndStamps()
  {
    var sut = TechnologyAggregate.Create("Tech", null, null, null, Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Deactivate(by);

    Assert.False(sut.IsActive);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Activate_SetsActiveAndStamps()
  {
    var sut = TechnologyAggregate.Create("Tech", null, null, null, Guid.NewGuid());
    sut.Deactivate(Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Activate(by);

    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }
}
