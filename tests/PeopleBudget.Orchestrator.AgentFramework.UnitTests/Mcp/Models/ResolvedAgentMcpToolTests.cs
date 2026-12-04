using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Mcp.Models;

public class ResolvedAgentMcpToolTests
{
  private static Skill NewSkill()
    => Skill.Create("jira-read", "desc", ESkillCategory.Knowledge, Guid.NewGuid());

  [Fact]
  public void Constructor_ExposesAllProperties()
  {
    var skill = NewSkill();

    var tool = new ResolvedAgentMcpTool(skill, "fn", "req", "srv", "the description");

    Assert.Same(skill, tool.Skill);
    Assert.Equal("fn", tool.FunctionName);
    Assert.Equal("req", tool.RequestedToolName);
    Assert.Equal("srv", tool.ServerName);
    Assert.Equal("the description", tool.Description);
  }

  [Fact]
  public void Records_WithSameValues_AreEqual()
  {
    var skill = NewSkill();
    var a = new ResolvedAgentMcpTool(skill, "fn", "req", "srv", "desc");
    var b = new ResolvedAgentMcpTool(skill, "fn", "req", "srv", "desc");

    Assert.Equal(a, b);
    Assert.Equal(a.GetHashCode(), b.GetHashCode());
  }

  [Fact]
  public void WithExpression_ProducesDifferentValue()
  {
    var tool = new ResolvedAgentMcpTool(NewSkill(), "fn", "req", "srv", "desc");

    var changed = tool with { FunctionName = "other" };

    Assert.NotEqual(tool, changed);
    Assert.Equal("other", changed.FunctionName);
    Assert.Contains("req", tool.ToString());
  }
}
