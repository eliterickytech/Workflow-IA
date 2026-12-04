using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Mcp.Models;

public class ResolvedAgentMcpToolCatalogTests
{
  private static ResolvedAgentMcpTool NewTool()
  {
    var skill = Skill.Create("jira-read", "desc", ESkillCategory.Knowledge, Guid.NewGuid());
    return new ResolvedAgentMcpTool(skill, "jira_get_issue", "get_issue", "jira", "desc");
  }

  [Fact]
  public void Constructor_ExposesAllProperties()
  {
    var tools = new[] { NewTool() };
    var names = new[] { "get_issue" };
    var servers = new[] { "jira" };

    var catalog = new ResolvedAgentMcpToolCatalog(tools, names, servers);

    Assert.Same(tools, catalog.Tools);
    Assert.Equal(names, catalog.AllowedToolNames);
    Assert.Equal(servers, catalog.AllowedServers);
  }

  [Fact]
  public void Records_WithSameReferences_AreEqual()
  {
    var tools = new[] { NewTool() };
    var names = new[] { "get_issue" };
    var servers = new[] { "jira" };

    var a = new ResolvedAgentMcpToolCatalog(tools, names, servers);
    var b = new ResolvedAgentMcpToolCatalog(tools, names, servers);

    Assert.Equal(a, b);
    Assert.Equal(a.GetHashCode(), b.GetHashCode());
  }

  [Fact]
  public void ToString_IsNotEmpty()
  {
    var catalog = new ResolvedAgentMcpToolCatalog(
      new[] { NewTool() },
      new[] { "get_issue" },
      new[] { "jira" });

    Assert.False(string.IsNullOrEmpty(catalog.ToString()));
  }
}
