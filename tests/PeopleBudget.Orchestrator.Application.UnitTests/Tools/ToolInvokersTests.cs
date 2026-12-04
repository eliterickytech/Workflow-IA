using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Tools;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Application.Services.Tools;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;
using ToolAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Tool.Tool;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Tools;

/// <summary>"Quem esta invocando" a tool sai da auditoria do gateway MCP (mcp tool call), agrupado
/// por usuario, no escopo de projeto da sessao.</summary>
public class ToolInvokersTests
{
  private static readonly Guid Actor = Guid.NewGuid();
  private static readonly Guid Project = Guid.NewGuid();

  private static AuditLog Call(string gatewayTool, string email, bool success = true, string? userId = null)
    => AuditLog.Create(
      McpGatewayService.AuditAction,
      userId ?? email,
      email,
      details: new Dictionary<string, string>
      {
        ["tool"] = gatewayTool,
        ["server"] = gatewayTool.Split("__")[0],
        ["success"] = success ? "true" : "false",
      },
      projectId: Project);

  [Theory]
  [InlineData("orchestrator__orchestrator_db_read_find", "orchestrator_db_read", "orchestrator", true)]
  [InlineData("orchestrator__orchestrator_db_read", "orchestrator_db_read", "orchestrator", true)]
  [InlineData("orchestrator__orchestrator_db_reader", "orchestrator_db_read", "orchestrator", false)]
  [InlineData("playwright__browser_navigate", "browser_navigate", null, true)]
  [InlineData("other__browser_navigate", "browser_navigate", "playwright", false)]
  [InlineData("playwright__browser_navigate_back", "browser_navigate", "playwright", true)]
  [InlineData("", "browser_navigate", null, false)]
  public void Matches_UsesExactNameOrFamilyAndServer(string gatewayTool, string toolName, string? server, bool expected)
    => Assert.Equal(expected, ToolInvocationResolver.Matches(gatewayTool, null, toolName, server));

  [Fact]
  public void DetailPattern_MatchesFamilyOnly()
  {
    var regex = new System.Text.RegularExpressions.Regex(ToolInvocationResolver.DetailPattern("orchestrator_db_read"));
    Assert.Matches(regex, "orchestrator__orchestrator_db_read_find");
    Assert.Matches(regex, "orchestrator__orchestrator_db_read");
    Assert.DoesNotMatch(regex, "orchestrator__orchestrator_db_reader");
  }

  [Fact]
  public void Summarize_GroupsByActorWithFailuresAndGatewayTools()
  {
    var calls = new[]
    {
      Call("orchestrator__orchestrator_db_read_find", "ana@x.com", userId: "u1"),
      Call("orchestrator__orchestrator_db_read_count", "ana@x.com", success: false, userId: "u1"),
      Call("orchestrator__orchestrator_db_read_find", "bia@x.com", userId: "u2"),
      Call("orchestrator__jira_get_issue", "bia@x.com", userId: "u2"),
    };

    var invokers = ToolInvocationResolver.Summarize(calls, "orchestrator_db_read", "orchestrator");

    Assert.Equal(2, invokers.Count);
    var ana = invokers[0];
    Assert.Equal("ana@x.com", ana.ActorEmail);
    Assert.Equal(2, ana.Calls);
    Assert.Equal(1, ana.Failures);
    Assert.Equal(
      new[] { "orchestrator__orchestrator_db_read_count", "orchestrator__orchestrator_db_read_find" },
      ana.GatewayTools);
    Assert.Equal(1, invokers[1].Calls);
  }

  private readonly IToolRepository _tools = Substitute.For<IToolRepository>();
  private readonly IMcpServerRepository _servers = Substitute.For<IMcpServerRepository>();
  private readonly IAuditLogRepository _audit = Substitute.For<IAuditLogRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private GetToolInvokersQueryHandler NewHandler() => new(_tools, _servers, _audit, _currentUser);

  [Fact]
  public async Task Handle_ReadsGatewayAuditInScope()
  {
    var tool = ToolAggregate.Create("jira_get_issue", Actor);
    _tools.GetByIdAsync(Arg.Any<ToolId>(), Arg.Any<CancellationToken>()).Returns(tool);
    var server = McpServerAggregate.Create("orchestrator", "stdio", "{ORCHESTRATOR_NATIVE}");
    server.AddTool("jira_get_issue", "Busca issue");
    _servers.ListAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { server });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.Of(new[] { Project }));
    _audit.ListByActionSinceAsync(
        Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
      .Returns(new[] { Call("orchestrator__jira_get_issue", "ana@x.com"), Call("orchestrator__jira_get_issue", "ana@x.com") });

    var dto = await NewHandler().Handle(new GetToolInvokersQuery(tool.Id.Value.ToString(), Days: 7), CancellationToken.None);

    Assert.Equal("orchestrator", dto.ServerName);
    Assert.Equal(7, dto.WindowDays);
    Assert.Equal(2, dto.TotalCalls);
    Assert.False(dto.Truncated);
    Assert.Equal("ana@x.com", Assert.Single(dto.Invokers).ActorEmail);
    await _audit.Received(1).ListByActionSinceAsync(
      McpGatewayService.AuditAction,
      Arg.Any<DateTime>(),
      "tool",
      Arg.Any<string?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(ids => ids != null && ids.Contains(Project)),
      GetToolInvokersQueryHandler.MaxCalls,
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_ToolOfOtherProject_NotFound()
  {
    var tool = ToolAggregate.Create("jira_get_issue", Actor);
    tool.AssignProject(Guid.NewGuid(), Actor);
    _tools.GetByIdAsync(Arg.Any<ToolId>(), Arg.Any<CancellationToken>()).Returns(tool);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.Of(new[] { Project }));

    await Assert.ThrowsAsync<ToolNotFoundException>(
      () => NewHandler().Handle(new GetToolInvokersQuery(tool.Id.Value.ToString()), CancellationToken.None));
  }
}
