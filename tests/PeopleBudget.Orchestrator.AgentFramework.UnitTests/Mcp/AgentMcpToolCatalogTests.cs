using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Mcp;

public class AgentMcpToolCatalogTests
{
  private readonly ISkillRepository _repository = Substitute.For<ISkillRepository>();
  private readonly IMcpServerRepository _serverRepository = Substitute.For<IMcpServerRepository>();

  private readonly IProjectCapabilityProfileResolver _profiles = Substitute.For<IProjectCapabilityProfileResolver>();

  /// <summary>Por padrao todo servidor pedido esta cadastrado e ativo; o teste que precisa de
  /// outro estado registra o seu.</summary>
  public AgentMcpToolCatalogTests()
    => _serverRepository.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(call => McpServerAggregate.Create(call.Arg<string>(), "stdio", "npx", null));

  private AgentMcpToolCatalog NewCatalog()
    => new(_repository, _serverRepository, _profiles);

  private static Agent NewAgent()
    => Agent.Create("A", "d", Guid.NewGuid());

  private static Skill NewMcpSkill(
    string name = "jira-read",
    string description = "Read issue",
    string? server = "jira",
    string? tool = "get_issue")
  {
    var skill = Skill.Create(name, description, ESkillCategory.Knowledge, Guid.NewGuid());
    if (tool is not null)
      skill.ConfigureMCP(server!, tool);
    return skill;
  }

  private void Register(Skill skill)
    => _repository.GetByIdAsync(skill.Id, Arg.Any<CancellationToken>()).Returns(skill);

  [Fact]
  public async Task ResolveAsync_ActiveMcpSkill_IsResolved()
  {
    var skill = NewMcpSkill();
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    var tool = Assert.Single(result.Tools);
    Assert.Equal("jira_get_issue", tool.FunctionName);
    Assert.Equal("get_issue", tool.RequestedToolName);
    Assert.Equal("jira", tool.ServerName);
    Assert.Equal("Read issue", tool.Description);
    Assert.Equal(new[] { "get_issue" }, result.AllowedToolNames);
    Assert.Equal(new[] { "jira" }, result.AllowedServers);
  }

  [Fact]
  public async Task ResolveAsync_SkillNotFound_IsExcluded()
  {
    var agent = NewAgent();
    agent.AssignSkill(SkillId.CreateNew()); // repo devolve null

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_InactiveSkill_IsExcluded()
  {
    var skill = NewMcpSkill();
    skill.Deactivate();
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_SkillWithoutMcpTool_IsExcluded()
  {
    var skill = NewMcpSkill(tool: null); // sem ConfigureMCP -> MCPToolName nulo
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_BlankServerName_DefaultsToDefault()
  {
    var skill = NewMcpSkill(server: "   ", tool: "run_query");
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    var tool = Assert.Single(result.Tools);
    Assert.Equal("default", tool.ServerName);
    Assert.Equal("default_run_query", tool.FunctionName);
  }

  [Fact]
  public async Task ResolveAsync_BlankDescription_FallsBackToName()
  {
    var skill = NewMcpSkill(name: "jira-read", description: "   ");
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Equal("jira-read", Assert.Single(result.Tools).Description);
  }

  [Fact]
  public async Task ResolveAsync_SanitizesAndTrimsFunctionName()
  {
    var skill = NewMcpSkill(server: "Jira Cloud", tool: "get-issue!");
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    var tool = Assert.Single(result.Tools);
    Assert.Equal("jira_cloud_get_issue", tool.FunctionName);
    Assert.Equal("get-issue!", tool.RequestedToolName);
    Assert.Equal("Jira Cloud", tool.ServerName);
  }

  [Fact]
  public async Task ResolveAsync_DuplicateToolsAndServers_AreDistinctCaseInsensitive()
  {
    var s1 = NewMcpSkill(name: "s1", server: "jira", tool: "get_issue");
    var s2 = NewMcpSkill(name: "s2", server: "JIRA", tool: "GET_ISSUE");
    Register(s1);
    Register(s2);
    var agent = NewAgent();
    agent.AssignSkill(s1.Id);
    agent.AssignSkill(s2.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Equal(2, result.Tools.Count);
    Assert.Single(result.AllowedToolNames);
    Assert.Single(result.AllowedServers);
  }

  [Fact]
  public async Task ResolveAsync_AgentWithoutSkills_ReturnsEmptyCatalog()
  {
    var result = await NewCatalog().ResolveAsync(NewAgent(), null);

    Assert.Empty(result.Tools);
    Assert.Empty(result.AllowedToolNames);
    Assert.Empty(result.AllowedServers);
  }

  // ==== Filtro do Portal: IsActive do servidor + IsEnabled da tool ====

  private void RegisterServer(McpServerAggregate server)
    => _serverRepository.GetByNameAsync(server.Name, Arg.Any<CancellationToken>()).Returns(server);

  [Fact]
  public async Task ResolveAsync_InactiveServer_ExcludesItsTools()
  {
    var skill = NewMcpSkill();
    Register(skill);
    var server = McpServerAggregate.Create("jira", "stdio", "npx jira-mcp");
    server.Deactivate();
    RegisterServer(server);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_DisabledTool_IsExcluded()
  {
    var skill = NewMcpSkill();
    Register(skill);
    var server = McpServerAggregate.Create("jira", "stdio", "npx jira-mcp");
    var tool = server.AddTool("get_issue", "desc");
    server.SetToolEnabled(tool.Id, false);
    RegisterServer(server);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_ActiveServerWithEnabledTool_IsResolved()
  {
    var skill = NewMcpSkill();
    Register(skill);
    var server = McpServerAggregate.Create("jira", "stdio", "npx jira-mcp");
    server.AddTool("get_issue", "desc");
    RegisterServer(server);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Single(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_ServerNotRegistered_KeepsTool()
  {
    // Mapeamento por nome pode preceder o cadastro em mcp_servers: sem registro,
    // a tool continua valendo (comportamento historico).
    var skill = NewMcpSkill();
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Single(result.Tools);
  }

  private Guid ProjectWith(params string[] capabilities)
  {
    var projectId = Guid.NewGuid();
    _profiles.ResolveAsync(projectId, Arg.Any<CancellationToken>())
      .Returns(UserCapabilityProfile.FromCapabilities(capabilities));
    return projectId;
  }

  private McpServerAggregate RegisterServer(string name, params string[] requires)
  {
    var server = McpServerAggregate.Create(name, "stdio", "npx", null);
    server.ReplaceRequires(requires);
    _serverRepository.GetByNameAsync(name, Arg.Any<CancellationToken>()).Returns(server);
    return server;
  }

  /// <summary>O workflow aplica o mesmo corte do gateway: servidor cujo requisito o projeto da
  /// execucao nao atende nao vira tool do agente.</summary>
  [Fact]
  public async Task ResolveAsync_ServerWhoseRequiresTheProjectDoesNotMeet_IsSkipped()
  {
    var skill = NewMcpSkill(server: "linear", tool: "list_issues");
    Register(skill);
    RegisterServer("linear", "tracker:linear");
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, ProjectWith("tracker:jira"));

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_ServerWhoseRequiresTheProjectMeets_IsResolved()
  {
    var skill = NewMcpSkill(server: "linear", tool: "list_issues");
    Register(skill);
    RegisterServer("linear", "tracker:linear");
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, ProjectWith("tracker:linear"));

    Assert.Single(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_ServerOfAnotherProject_IsSkipped()
  {
    var skill = NewMcpSkill(server: "interno", tool: "consulta");
    Register(skill);
    RegisterServer("interno").AssignProject(Guid.NewGuid(), Guid.NewGuid());
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, ProjectWith());

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ResolveAsync_SkillWhoseRequiresTheProjectDoesNotMeet_IsSkipped()
  {
    var skill = NewMcpSkill();
    skill.ReplaceRequires(["tracker:jira"]);
    Register(skill);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, ProjectWith("tracker:linear"));

    Assert.Empty(result.Tools);
  }

  /// <summary>O perfil resolvido segue junto no catalogo: e com ele que o provider corta as
  /// tools proprias, sem resolver o projeto de novo.</summary>
  [Fact]
  public async Task ResolveAsync_CarriesTheProjectProfile()
  {
    var result = await NewCatalog().ResolveAsync(NewAgent(), ProjectWith("tracker:jira"));

    Assert.NotNull(result.Profile);
    Assert.True(CapabilityMatcher.IsApplicable(["tracker:jira"], result.Profile!));
  }

  /// <summary>Skill que aponta para servidor que nao esta cadastrado no Portal nao vira tool do
  /// agente: MCP so existe pelo catalogo.</summary>
  [Fact]
  public async Task ResolveAsync_ServerNotRegisteredInThePortal_IsSkipped()
  {
    var skill = NewMcpSkill(server: "fora-do-portal", tool: "qualquer");
    Register(skill);
    _serverRepository.GetByNameAsync("fora-do-portal", Arg.Any<CancellationToken>())
      .Returns((McpServerAggregate?)null);
    var agent = NewAgent();
    agent.AssignSkill(skill.Id);

    var result = await NewCatalog().ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  // ==== Tools atribuidas direto ao agente (agents.tools) ====

  private readonly IToolRepository _tools = Substitute.For<IToolRepository>();

  private AgentMcpToolCatalog NewCatalogWithTools(params McpServerAggregate[] servers)
  {
    _serverRepository.GetAllAsync(Arg.Any<CancellationToken>()).Returns(servers);
    return new(_repository, _serverRepository, _profiles, _tools);
  }

  private Domain.Aggregates.Tool.Tool RegisterTool(string name, string content = "desc")
  {
    var tool = Domain.Aggregates.Tool.Tool.Create(name, Guid.NewGuid(), content: content);
    _tools.GetByIdAsync(tool.Id, Arg.Any<CancellationToken>()).Returns(tool);
    return tool;
  }

  private static McpServerAggregate Server(string name, bool active = true, params string[] tools)
  {
    var server = McpServerAggregate.Create(name, "stdio", "npx", null, isActive: active);
    foreach (var tool in tools)
      server.AddTool(tool, null, true);
    return server;
  }

  [Fact]
  public async Task ToolAtribuidaAoAgente_ViraToolDoServidorQueAAnuncia()
  {
    var tool = RegisterTool("repo_create_branch", "Cria uma branch nova no repositório.");
    var agent = NewAgent();
    agent.AssignTool(tool.Id);

    var result = await NewCatalogWithTools(Server("azure-devops", tools: "repo_create_branch")).ResolveAsync(agent, null);

    var resolved = Assert.Single(result.Tools);
    Assert.Null(resolved.Skill);
    Assert.Equal("azure_devops_repo_create_branch", resolved.FunctionName);
    Assert.Equal("azure-devops", resolved.ServerName);
    Assert.Equal("Cria uma branch nova no repositório.", resolved.Description);
    Assert.Contains("azure-devops", result.AllowedServers);
  }

  [Fact]
  public async Task ToolAtribuida_ServidorInativo_NaoEntra()
  {
    var tool = RegisterTool("browser_click");
    var agent = NewAgent();
    agent.AssignTool(tool.Id);

    var result = await NewCatalogWithTools(Server("playwright", active: false, tools: "browser_click")).ResolveAsync(agent, null);

    Assert.Empty(result.Tools);
  }

  [Fact]
  public async Task ToolAtribuida_ServidaPorDoisAmbientes_EntraPelosDois()
  {
    var tool = RegisterTool("product_db_find");
    var agent = NewAgent();
    agent.AssignTool(tool.Id);

    var result = await NewCatalogWithTools(
      Server("mongodb-dev", tools: "product_db_find"),
      Server("mongodb-prod", tools: "product_db_find")).ResolveAsync(agent, null);

    Assert.Equal(new[] { "mongodb_dev_product_db_find", "mongodb_prod_product_db_find" },
      result.Tools.Select(t => t.FunctionName).OrderBy(n => n));
  }
}
