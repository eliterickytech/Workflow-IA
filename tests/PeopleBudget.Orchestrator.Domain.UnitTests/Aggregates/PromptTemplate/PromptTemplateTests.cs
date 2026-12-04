using PromptTemplateAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate.PromptTemplate;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.PromptTemplate;

public class PromptTemplateTests
{
  [Fact]
  public void Create_SetsDefaultsTrimsAndFallbackVersion()
  {
    var createdBy = Guid.NewGuid();

    var sut = PromptTemplateAggregate.Create("  Greeting  ", "hello", createdBy, "  Ana  ");

    Assert.Equal("Greeting", sut.Name);
    Assert.Equal("Ana", sut.DisplayName);
    Assert.Equal("hello", sut.Content);
    Assert.Equal("v1", sut.Version);
    Assert.Equal(createdBy, sut.CreatedBy);
    Assert.Null(sut.UpdatedBy);
    Assert.True(sut.IsActive);
    Assert.Equal(sut.CreatedAt, sut.UpdatedAt);
    Assert.NotEqual(default(DateTime), sut.CreatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
  }

  [Fact]
  public void Create_BlankDisplayName_FallsBackToName()
  {
    var sut = PromptTemplateAggregate.Create("  Greeting  ", "hello", Guid.NewGuid(), "   ");

    Assert.Equal("Greeting", sut.DisplayName);
  }

  [Fact]
  public void Create_WithExplicitVersion_TrimsIt()
  {
    var sut = PromptTemplateAggregate.Create("N", "c", Guid.NewGuid(), version: "  v3  ");

    Assert.Equal("v3", sut.Version);
  }

  [Fact]
  public void Create_MapsAndTrimsAllOptionalFields()
  {
    var sut = PromptTemplateAggregate.Create(
      "N", "c", Guid.NewGuid(),
      displayName: "  Disp  ",
      groupBy: "  DevOps  ",
      description: "  desc  ",
      tooltip: "  tip  ",
      version: "v2");

    Assert.Equal("Disp", sut.DisplayName);
    Assert.Equal("DevOps", sut.GroupBy);
    Assert.Equal("desc", sut.Description);
    Assert.Equal("tip", sut.Tooltip);
    Assert.Equal("v2", sut.Version);
  }

  [Fact]
  public void Create_NullContentAndOptionals_BecomeEmptyStrings()
  {
    var sut = PromptTemplateAggregate.Create("N", content: null!, Guid.NewGuid());

    Assert.Equal(string.Empty, sut.Content);
    Assert.Equal("N", sut.DisplayName);
    Assert.Equal(string.Empty, sut.Description);
    Assert.Equal(string.Empty, sut.GroupBy);
    Assert.Equal(string.Empty, sut.Tooltip);
  }

  [Fact]
  public void Update_ReplacesFieldsAndTouchesUpdatedAt()
  {
    var sut = PromptTemplateAggregate.Create("N", "c", Guid.NewGuid(), version: "v1");
    var createdAt = sut.CreatedAt;
    var updatedBy = Guid.NewGuid();

    sut.Update("  Renamed  ", "new content", updatedBy, groupBy: "  Skills  ", version: "  v2  ");

    Assert.Equal("Renamed", sut.Name);
    Assert.Equal("new content", sut.Content);
    Assert.Equal("Skills", sut.GroupBy);
    Assert.Equal("v2", sut.Version);
    Assert.Equal(updatedBy, sut.UpdatedBy);
    Assert.Equal(createdAt, sut.CreatedAt);
    Assert.True(sut.UpdatedAt >= createdAt);
  }

  [Fact]
  public void Update_NullContentAndBlankDisplayName_BecomeEmptyAndName()
  {
    var sut = PromptTemplateAggregate.Create("N", "c", Guid.NewGuid());

    sut.Update("N", content: null!, Guid.NewGuid());

    Assert.Equal(string.Empty, sut.Content);
    Assert.Equal("N", sut.DisplayName);
  }

  [Fact]
  public void Update_BlankVersion_PreservesExisting()
  {
    var sut = PromptTemplateAggregate.Create("N", "c", Guid.NewGuid(), version: "v5");

    sut.Update("N", "c", Guid.NewGuid(), version: "   ");

    Assert.Equal("v5", sut.Version);
  }

  [Fact]
  public void Deactivate_SetsInactiveAndStampsUpdatedBy()
  {
    var updatedBy = Guid.NewGuid();
    var sut = PromptTemplateAggregate.Create("N", "c", Guid.NewGuid());

    sut.Deactivate(updatedBy);

    Assert.False(sut.IsActive);
    Assert.Equal(updatedBy, sut.UpdatedBy);
  }
}
