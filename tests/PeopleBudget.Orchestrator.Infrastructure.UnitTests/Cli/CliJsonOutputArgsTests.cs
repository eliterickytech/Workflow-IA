using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Onde entra o pedido de saida estruturada do codex e do copilot em cada argv da rota one-shot.
/// </summary>
public class CliJsonOutputArgsTests
{
  private static readonly string[] NoExtra = Array.Empty<string>();
  private static readonly Guid Session = Guid.Parse("7f3a9c21-4b8e-4d6a-9e11-2c5f8a0b1d33");

  /// <summary>O <c>--json</c> e opcao do <c>exec</c>: vem logo depois dele, e o prompt depois do <c>--</c>.</summary>
  [Fact]
  public void Direct_Codex_WithJson_RunsExecJson()
  {
    var args = CliSessionManager.BuildDirectArgs("codex", "-oi", NoExtra, jsonOutput: true);

    Assert.Equal(["exec", "--json"], args[..2]);
    Assert.Contains("--dangerously-bypass-approvals-and-sandbox", args);
    Assert.Equal(["--", "-oi"], args[^2..]);
  }

  [Fact]
  public void Direct_Codex_WithoutJson_KeepsTheHistoricArgs()
  {
    var args = CliSessionManager.BuildDirectArgs("codex", "oi", NoExtra);

    Assert.DoesNotContain("exec", args);
    Assert.DoesNotContain("--json", args);
  }

  [Fact]
  public void Direct_Copilot_WithJson_AsksForJsonl()
  {
    var args = CliSessionManager.BuildDirectArgs("copilot", "oi", NoExtra, jsonOutput: true);

    var format = Array.IndexOf(args, "--output-format");
    Assert.True(format >= 0);
    Assert.Equal("json", args[format + 1]);
    Assert.Contains("--allow-all-tools", args);
    Assert.Equal("oi", args[Array.IndexOf(args, "--prompt") + 1]);
  }

  [Fact]
  public void Direct_Copilot_WithoutJson_DoesNotAskForIt()
    => Assert.DoesNotContain("--output-format", CliSessionManager.BuildDirectArgs("copilot", "oi", NoExtra));

  [Fact]
  public void Resume_Copilot_WithJson_KeepsSessionAndSilent()
  {
    var args = CliSessionManager.BuildResumeArgs(
      "copilot", "oi", new CliConversation(Session, IsNew: false), NoExtra, jsonOutput: true);

    Assert.Contains("--silent", args);
    Assert.Equal(Session.ToString("D"), args[Array.IndexOf(args, "--session-id") + 1]);
    Assert.Equal("json", args[Array.IndexOf(args, "--output-format") + 1]);
    Assert.Equal("oi", args[Array.IndexOf(args, "--prompt") + 1]);
  }

  [Fact]
  public void Stdin_Codex_WithJson_PutsItRightAfterExec()
  {
    var args = CliSessionManager.BuildStdinArgs("codex", conversation: null, NoExtra, jsonOutput: true);

    Assert.Equal(["exec", "--json"], args[..2]);
    Assert.Equal("-", args[^1]);
  }

  [Fact]
  public void Stdin_Copilot_WithJson_AsksForJsonlWithoutPrompt()
  {
    var args = CliSessionManager.BuildStdinArgs(
      "copilot", new CliConversation(Session, IsNew: true), NoExtra, jsonOutput: true);

    Assert.Equal("json", args[Array.IndexOf(args, "--output-format") + 1]);
    Assert.Contains("--session-id", args);
    Assert.DoesNotContain("-p", args);
    Assert.DoesNotContain("--prompt", args);
  }
}
