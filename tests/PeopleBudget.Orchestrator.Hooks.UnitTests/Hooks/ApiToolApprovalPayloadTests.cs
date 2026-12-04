using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

public class ApiToolApprovalPayloadTests
{
  [Theory]
  [InlineData("api", "api")]
  [InlineData("codex", "cli")]
  [InlineData("claude", "cli")]
  public void Approval_IdentifiesApiAndCliWithoutLosingExecutionContext(string tool, string route)
  {
    var execution = Guid.NewGuid().ToString();
    var query = new ToolApprovalQuery("Write", "{\"file_path\":\"source.cs\"}", execution, "repo");
    var payload = ToolApprovalClient.BuildBody(query, tool, execution, "ExpertDeveloper");
    Assert.Equal(route, payload["route"]!.GetValue<string>());
    Assert.Equal(execution, payload["executionId"]!.GetValue<string>());
    Assert.Equal("ExpertDeveloper", payload["agentName"]!.GetValue<string>());
    if (tool == "api") Assert.Null(payload["cliTool"]);
    else Assert.Equal(tool, payload["cliTool"]!.GetValue<string>());
  }
}
