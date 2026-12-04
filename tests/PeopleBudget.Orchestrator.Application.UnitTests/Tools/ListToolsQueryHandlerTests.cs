using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Tools;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using ToolAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Tool.Tool;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Tools;

/// <summary>A listagem de tools carimba o grupo (servidor) e quem usa cada tool, dentro do escopo
/// de projeto da sessao.</summary>
public class ListToolsQueryHandlerTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  private readonly IToolRepository _tools = Substitute.For<IToolRepository>();
  private readonly IAgentRepository _agents = Substitute.For<IAgentRepository>();
  private readonly ISkillRepository _skills = Substitute.For<ISkillRepository>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly IMcpServerRepository _servers = Substitute.For<IMcpServerRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public ListToolsQueryHandlerTests()
  {
    _agents.FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<AgentAggregate>());
    _skills.FindAsync(Arg.Any<ISpecification<Skill>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Skill>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<WorkflowAggregate>());
    _servers.ListAllAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<McpServerAggregate>());
    Scope(ProjectScope.All);
  }

  private ListToolsQueryHandler NewHandler() => new(_tools, _agents, _skills, _workflows, _servers, _currentUser);

  private void Scope(ProjectScope scope)
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(scope);

  [Fact]
  public async Task Handle_StampsServerAndUsage()
  {
    var tool = ToolAggregate.Create("jira_get_issue", Actor, content: "Busca issue", whenToUse: "Ao comecar", example: "DRH-1");
    _tools.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(new[] { tool });

    var server = McpServerAggregate.Create("orchestrator", "stdio", "{ORCHESTRATOR_NATIVE}");
    server.AddTool("jira_get_issue", "Busca issue");
    _servers.ListAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { server });

    var skill = Skill.Create("jira-connector", "Conector", ESkillCategory.Knowledge, Actor);
    skill.ConfigureMCP("orchestrator", "jira_get_issue");
    _skills.FindAsync(Arg.Any<ISpecification<Skill>>(), Arg.Any<CancellationToken>()).Returns(new[] { skill });

    var agent = AgentAggregate.Create("ProductOwner", "PO", Actor);
    agent.AssignSkill(skill.Id);
    _agents.FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>()).Returns(new[] { agent });

    var workflow = WorkflowAggregate.Create("sdd-simple", "w", EWorkflowType.Simple, EWorkflowContext.Backend, Actor);
    workflow.AddStep(agent.Id, agent.Name, 1);
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>()).Returns(new[] { workflow });

    var dto = Assert.Single(await NewHandler().Handle(new ListToolsQuery(), CancellationToken.None));

    Assert.Equal("orchestrator", dto.ServerName);
    Assert.Equal("Ao comecar", dto.WhenToUse);
    Assert.Equal("DRH-1", dto.Example);
    Assert.NotNull(dto.UsedBy);
    Assert.Equal("ProductOwner", Assert.Single(dto.UsedBy!.Agents).Name);
    Assert.Equal("jira-connector", Assert.Single(dto.UsedBy.Skills).Name);
    Assert.Equal("sdd-simple", Assert.Single(dto.UsedBy.Workflows).Name);
  }

  [Fact]
  public async Task Handle_AgentOfAnotherProject_DoesNotCountAsUsage()
  {
    var mine = Guid.NewGuid();
    var other = Guid.NewGuid();
    Scope(ProjectScope.Of([mine]));

    var tool = ToolAggregate.Create("create_diagram", Actor);
    _tools.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(new[] { tool });

    var foreign = AgentAggregate.Create("Arquiteto", "Agente", Actor);
    foreign.AssignTool(tool.Id);
    foreign.AssignProject(other, Actor);
    var local = AgentAggregate.Create("Dev", "Agente", Actor);
    local.AssignTool(tool.Id);
    local.AssignProject(mine, Actor);
    _agents.FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>()).Returns(new[] { foreign, local });

    var dto = Assert.Single(await NewHandler().Handle(new ListToolsQuery(), CancellationToken.None));

    Assert.Equal("Dev", Assert.Single(dto.UsedBy!.Agents).Name);
  }

  [Fact]
  public async Task Handle_ToolWithoutServerOrUsers_HasNullServerAndEmptyUsage()
  {
    _tools.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(new[] { ToolAggregate.Create("legacy_tool", Actor) });

    var dto = Assert.Single(await NewHandler().Handle(new ListToolsQuery(), CancellationToken.None));

    Assert.Null(dto.ServerName);
    Assert.Empty(dto.UsedBy!.Agents);
    Assert.Empty(dto.UsedBy.Skills);
    Assert.Empty(dto.UsedBy.Workflows);
  }

  [Fact]
  public async Task Handle_NoTools_SkipsTheOtherCatalogs()
  {
    _tools.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<ToolAggregate>());

    var result = await NewHandler().Handle(new ListToolsQuery(), CancellationToken.None);

    Assert.Empty(result);
    await _agents.DidNotReceive().FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>());
  }
}
