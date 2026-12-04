using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.UnitTests.Cli;

public class CliAutoApprovalArgsTests
{
  [Theory]
  [InlineData("claude", "--dangerously-skip-permissions")]
  [InlineData("codex", "--dangerously-bypass-approvals-and-sandbox")]
  [InlineData("copilot", "--allow-all-tools")]
  [InlineData("gemini", "--approval-mode=yolo")]
  public void For_KnownCli_ReturnsExpectedFlag(string tool, string expected)
    => Assert.Equal(new[] { expected }, CliAutoApprovalArgs.For(tool));

  [Fact]
  public void For_IsCaseInsensitive_AndTrims()
    => Assert.Equal(new[] { "--allow-all-tools" }, CliAutoApprovalArgs.For("  Copilot "));

  [Theory]
  [InlineData("unknown")]
  [InlineData("")]
  [InlineData(null)]
  public void For_UnknownOrBlank_IsEmpty(string? tool)
    => Assert.Empty(CliAutoApprovalArgs.For(tool!));
}
