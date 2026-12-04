using System.Text.Json;
using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Queries.DevOps;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// As tools de Jira e de DevOps substituem o REST que as skills faziam com credencial do ambiente.
/// O gateway so anuncia o que esta no cadastro do servidor proprio, entao toda tool nova tem de
/// estar tambem no seed; e o modo de escrita sai do nome, entao quem altera a issue precisa ter
/// "create"/"update" no nome.
/// </summary>
public class JiraAndDevOpsToolSetTests
{
  private readonly IJiraIssueService _jira = Substitute.For<IJiraIssueService>();
  private readonly IMediator _mediator = Substitute.For<IMediator>();

  private JiraMcpToolSet Jira() => new(new JiraTools(_jira));

  private DevOpsMcpToolSet DevOps() => new(_mediator);

  private IEnumerable<INativeMcpToolSet> Sets() => [Jira(), DevOps()];

  [Fact]
  public void Tools_DeclareParseableObjectSchema()
  {
    foreach (var tool in Sets().SelectMany(s => s.Tools))
    {
      using var document = JsonDocument.Parse(tool.InputSchemaJson);
      Assert.Equal("object", document.RootElement.GetProperty("type").GetString());
    }
  }

  [Fact]
  public void Jira_ServesOnlyJiraTrackerProjects_AndDevOpsOnlyAzureRepositories()
  {
    Assert.All(Jira().Tools, tool => Assert.Equal(["tracker:jira"], tool.Requires!));
    Assert.All(DevOps().Tools, tool => Assert.Equal(["repository:azuredevops"], tool.Requires!));
  }

  [Theory]
  [InlineData("jira_create_comment")]
  [InlineData("jira_create_worklog")]
  [InlineData("jira_update_status")]
  [InlineData("jira_create_issue")]
  public void WriteTools_AreClassifiedAsWrite(string tool)
    => Assert.Equal("write", Application.Models.Mcp.MCPToolAccessModeResolver.Resolve(null, tool));

  /// <summary>Tool que existe no codigo e falta no cadastro nunca chega ao harness.</summary>
  [Fact]
  public void EveryTool_IsSeededOnTheOwnServer()
  {
    var seed = Path.Combine(RepoRoot(), "src", "backend", "PeopleBudget.Orchestrator.Migrations", "Seed", "mcp_servers.json");
    using var document = JsonDocument.Parse(File.ReadAllText(seed));
    var own = document.RootElement.EnumerateArray()
      .Single(s => s.TryGetProperty("command", out var c)
        && c.ValueKind == JsonValueKind.String
        && c.GetString() == "{ORCHESTRATOR_NATIVE}");
    var seeded = own.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToHashSet();

    Assert.All(Sets().SelectMany(s => s.Tools), tool => Assert.Contains(tool.Name, seeded));
  }

  [Fact]
  public void ToolSets_ClaimOnlyTheirOwnTools()
  {
    Assert.True(Jira().Handles("jira_weekly_report"));
    Assert.False(Jira().Handles("devops_pr_context"));
    Assert.True(DevOps().Handles("devops_pr_context"));
    Assert.False(DevOps().Handles("jira_get_issue"));
  }

  [Fact]
  public async Task CreateWorklog_PassesSecondsStartedAndComment()
  {
    _jira.AddWorklogAsync(default!, default, default, default, default)
      .ReturnsForAnyArgs(new JiraWorklogDto("1", "ricardo", "Ricardo", null, 3600, "x"));

    await Jira().InvokeAsync("jira_create_worklog", new Dictionary<string, object>
    {
      ["issueKey"] = "RIC-1",
      ["timeSpentSeconds"] = 3600,
      ["started"] = "2026-10-15T08:00:00-03:00",
      ["comment"] = "analise",
    });

    await _jira.Received(1).AddWorklogAsync(
      "RIC-1", 3600, new DateTimeOffset(2026, 10, 15, 8, 0, 0, TimeSpan.FromHours(-3)), "analise", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task WeeklyReport_RejectsDateOutsideIsoFormat()
    => await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => Jira().InvokeAsync(
      "jira_weekly_report", new Dictionary<string, object> { ["start"] = "15/10/2026", ["end"] = "2026-10-16" }));

  [Fact]
  public async Task PrContext_ReturnsTheRegisteredContext()
  {
    _mediator.Send(Arg.Any<GetPrContextByRepoQuery>(), Arg.Any<CancellationToken>())
      .Returns(new PrContextDto("hr-peoplebudget-ui", "develop", "totvstfs", "HR-PeopleBudget", "pr-template-front.md"));

    var json = await DevOps().InvokeAsync("devops_pr_context", new Dictionary<string, object> { ["repoKey"] = "hr-peoplebudget-ui" });

    using var document = JsonDocument.Parse(json);
    Assert.Equal("develop", document.RootElement.GetProperty("targetBranch").GetString());
    Assert.Equal("pr-template-front.md", document.RootElement.GetProperty("prTemplateName").GetString());
  }

  [Fact]
  public async Task PrContext_UnknownRepository_SaysWhereToRegister()
  {
    _mediator.Send(Arg.Any<GetPrContextByRepoQuery>(), Arg.Any<CancellationToken>()).Returns((PrContextDto?)null);

    var ex = await Assert.ThrowsAsync<DomainException>(() => DevOps().InvokeAsync(
      "devops_pr_context", new Dictionary<string, object> { ["repoKey"] = "nao-existe" }));

    Assert.Contains("Portal", ex.Message);
  }

  private static string RepoRoot()
  {
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null && !Directory.Exists(Path.Combine(current.FullName, ".ai")))
      current = current.Parent;

    return current?.FullName ?? AppContext.BaseDirectory;
  }
}
