using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Skill;

public class SkillParameterTests
{
  [Fact]
  public void Constructor_SetsAllProperties()
  {
    var sut = new SkillParameter("path", "string", true, "/repo", "caminho do repo");

    Assert.Equal("path", sut.Name);
    Assert.Equal("string", sut.Type);
    Assert.True(sut.Required);
    Assert.Equal("/repo", sut.DefaultValue);
    Assert.Equal("caminho do repo", sut.Description);
  }

  [Fact]
  public void Constructor_OptionalArgs_DefaultToNull()
  {
    var sut = new SkillParameter("flag", "bool", false);

    Assert.Null(sut.DefaultValue);
    Assert.Null(sut.Description);
  }

  [Fact]
  public void Records_WithSameValues_AreEqual()
  {
    var a = new SkillParameter("path", "string", true, "/repo", "d");
    var b = new SkillParameter("path", "string", true, "/repo", "d");

    Assert.Equal(a, b);
  }

  [Fact]
  public void Records_WithDifferentValues_AreNotEqual()
  {
    var a = new SkillParameter("path", "string", true);
    var b = new SkillParameter("path", "string", false);

    Assert.NotEqual(a, b);
  }
}
