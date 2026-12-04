using PeopleBudget.Orchestrator.Application.Services.Tools;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using ToolAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Tool.Tool;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Tools;

/// <summary>"Por quem e utilizado" e o grupo (servidor) de cada tool, tirados do cadastro.</summary>
public class ToolUsageResolverTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  private static ToolAggregate NewTool(string name) => ToolAggregate.Create(name, Actor);

  private static AgentAggregate NewAgent(string name) => AgentAggregate.Create(name, "Agente", Actor);

  private static Skill NewSkill(string name, string description = "d", string? content = null)
    => Skill.Create(name, description, ESkillCategory.Knowledge, Actor, content);

  private static WorkflowAggregate NewWorkflow(string name, params AgentAggregate[] agents)
  {
    var workflow = WorkflowAggregate.Create(name, "w", EWorkflowType.Simple, EWorkflowContext.Backend, Actor);
    var order = 1;
    foreach (var agent in agents)
      workflow.AddStep(agent.Id, agent.Name, order++);
    return workflow;
  }

  [Fact]
  public void Resolve_DirectAssignment_ListsAgentAsDirect()
  {
    var tool = NewTool("create_diagram");
    var agent = NewAgent("SystemsArchitect");
    agent.AssignTool(tool.Id);

    var usage = ToolUsageResolver.Resolve([tool], [agent], [], [])[tool.Id];

    var used = Assert.Single(usage.Agents);
    Assert.Equal("SystemsArchitect", used.Name);
    Assert.True(used.Direct);
    Assert.Empty(used.ViaSkills);
    Assert.Empty(usage.Skills);
  }

  [Fact]
  public void Resolve_SkillWithMcpLink_ReachesAgentsThatHaveTheSkill()
  {
    var tool = NewTool("jira_get_issue");
    var skill = NewSkill("jira-connector");
    skill.ConfigureMCP("orchestrator", "jira_get_issue");
    var withSkill = NewAgent("ProductOwner");
    withSkill.AssignSkill(skill.Id);
    var withoutSkill = NewAgent("CodeReviewer");

    var usage = ToolUsageResolver.Resolve([tool], [withSkill, withoutSkill], [skill], [])[tool.Id];

    var linked = Assert.Single(usage.Skills);
    Assert.Equal("jira-connector", linked.Name);
    Assert.Equal(ToolUsageResolver.LinkMcp, linked.Link);
    var agent = Assert.Single(usage.Agents);
    Assert.Equal("ProductOwner", agent.Name);
    Assert.False(agent.Direct);
    Assert.Equal(new[] { "jira-connector" }, agent.ViaSkills);
  }

  [Fact]
  public void Resolve_AggregateName_MatchesSkillLinkedToFamilyMember()
  {
    var tool = NewTool("orchestrator_db_read");
    var skill = NewSkill("db");
    skill.ConfigureMCP("orchestrator", "orchestrator_db_read_find");

    var usage = ToolUsageResolver.Resolve([tool], [], [skill], [])[tool.Id];

    Assert.Equal(ToolUsageResolver.LinkMcp, Assert.Single(usage.Skills).Link);
  }

  [Fact]
  public void Resolve_SkillThatCitesTheToolByName_CountsAsMention()
  {
    var tool = NewTool("orchestrator_db_read");
    var skill = NewSkill("orchestrator-db-read", "Invoca a tool interna orchestrator_db_read para leitura controlada.");

    var usage = ToolUsageResolver.Resolve([tool], [], [skill], [])[tool.Id];

    Assert.Equal(ToolUsageResolver.LinkMention, Assert.Single(usage.Skills).Link);
  }

  [Fact]
  public void Resolve_NameInsideALongerIdentifier_IsNotAMention()
  {
    var tool = NewTool("orchestrator_db_read");
    var pages = NewTool("get_page");
    var skill = NewSkill("s", "d", "Use `orchestrator_db_read_find` e depois get_pages.");

    var usage = ToolUsageResolver.Resolve([tool, pages], [], [skill], []);

    Assert.Empty(usage[tool.Id].Skills);
    Assert.Empty(usage[pages.Id].Skills);
  }

  [Fact]
  public void Resolve_Workflow_ListedWhenAStepRunsAnAgentThatUsesTheTool()
  {
    var tool = NewTool("microsoft_docs_search");
    var user = NewAgent("ExpertDeveloper");
    user.AssignTool(tool.Id);
    var other = NewAgent("ProductOwner");
    var withUser = NewWorkflow("sdd-simple", other, user);
    var withoutUser = NewWorkflow("so-po", other);

    var usage = ToolUsageResolver.Resolve([tool], [user, other], [], [withUser, withoutUser])[tool.Id];

    var workflow = Assert.Single(usage.Workflows);
    Assert.Equal("sdd-simple", workflow.Name);
    Assert.Equal(new[] { "ExpertDeveloper" }, workflow.Agents);
  }

  [Fact]
  public void Resolve_InactiveAgentAndInactiveSkill_AreIgnored()
  {
    var tool = NewTool("create_diagram");
    var agent = NewAgent("SystemsArchitect");
    agent.AssignTool(tool.Id);
    agent.Deactivate();
    var skill = NewSkill("diagramas", "Usa create_diagram para desenhar.");
    skill.Deactivate();

    var usage = ToolUsageResolver.Resolve([tool], [agent], [skill], [])[tool.Id];

    Assert.Empty(usage.Agents);
    Assert.Empty(usage.Skills);
  }

  [Fact]
  public void Resolve_UnusedTool_ReturnsEmptyLists()
  {
    var tool = NewTool("search_shapes");

    var usage = ToolUsageResolver.Resolve([tool], [NewAgent("A")], [NewSkill("s")], [])[tool.Id];

    Assert.Empty(usage.Agents);
    Assert.Empty(usage.Skills);
    Assert.Empty(usage.Workflows);
  }

  [Fact]
  public void ResolveServerName_ExactToolName_ReturnsServer()
  {
    var drawio = McpServerAggregate.Create("drawio", "stdio", "npx");
    drawio.AddTool("create_diagram", "Cria um diagrama");
    var learn = McpServerAggregate.Create("microsoft-learn", "StreamableHttp", null, "https://learn.microsoft.com/api/mcp");
    learn.AddTool("microsoft_docs_search", "busca");

    Assert.Equal("drawio", ToolUsageResolver.ResolveServerName(NewTool("create_diagram"), [learn, drawio]));
  }

  [Fact]
  public void ResolveServerName_AggregateName_ReturnsServerOfTheFamily()
  {
    var orchestrator = McpServerAggregate.Create("orchestrator", "stdio", "{ORCHESTRATOR_NATIVE}");
    orchestrator.AddTool("workflow_api_get_execution", "busca");

    Assert.Equal("orchestrator", ToolUsageResolver.ResolveServerName(NewTool("workflow_api"), [orchestrator]));
  }

  [Fact]
  public void ResolveServerName_NoServerAnnouncesTheTool_ReturnsNull()
  {
    var drawio = McpServerAggregate.Create("drawio", "stdio", "npx");
    drawio.AddTool("create_diagram", "Cria um diagrama");

    Assert.Null(ToolUsageResolver.ResolveServerName(NewTool("legacy_tool"), [drawio]));
  }
}
