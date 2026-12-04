using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class CliSessionManagerDirectArgsTests
{
  private static readonly string[] NoExtra = System.Array.Empty<string>();

  [Fact]
  public void Copilot_IncludesAllowAllTools_AndPrompt()
  {
    var args = CliSessionManager.BuildDirectArgs("copilot", "oi", NoExtra, "claude-opus-4-8");

    Assert.Contains("--allow-all-tools", args);
    Assert.Contains("oi", args);
    Assert.Contains("--model", args);
    Assert.Contains("claude-opus-4-8", args);
    Assert.Contains("--prompt", args);
    Assert.DoesNotContain(args, a => a.Contains(' '));
  }

  /// <summary>RIC-215: o modelo vem do catalogo do provider no banco. Sem modelo
  /// resolvido a flag simplesmente nao vai, e a CLI usa o proprio padrao — melhor do
  /// que impor um nome fixo que pode nem existir na conta.</summary>
  [Fact]
  public void Copilot_WithoutResolvedModel_OmitsTheFlag()
  {
    var args = CliSessionManager.BuildDirectArgs("copilot", "oi", NoExtra);

    Assert.DoesNotContain("--model", args);
    Assert.Contains("--prompt", args);
    Assert.Contains("oi", args);
  }

  /// <summary>As demais CLIs escolhem o modelo pela propria configuracao do usuario:
  /// mandar a flag nelas seria inventar uma opcao que a ferramenta nao tem.</summary>
  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("gemini")]
  public void OtherClis_NeverReceiveTheModelFlag(string cliTool)
  {
    var args = CliSessionManager.BuildDirectArgs(cliTool, "oi", NoExtra, "algum-modelo");

    Assert.DoesNotContain("--model", args);
  }

  [Fact]
  public void Claude_IncludesSkipPermissions_BeforePromptSeparator()
  {
    var args = CliSessionManager.BuildDirectArgs("claude", "oi", NoExtra);

    Assert.Contains("--dangerously-skip-permissions", args);
    var separator = System.Array.IndexOf(args, "--");
    var flag = System.Array.IndexOf(args, "--dangerously-skip-permissions");
    Assert.True(flag >= 0 && separator >= 0 && flag < separator);
    Assert.Equal("oi", args[^1]);
  }

  [Fact]
  public void Codex_IncludesBypassFlag()
    => Assert.Contains("--dangerously-bypass-approvals-and-sandbox",
      CliSessionManager.BuildDirectArgs("codex", "oi", NoExtra));

  [Fact]
  public void Gemini_Yolo_AddedWhenExtraArgsEmpty()
    => Assert.Contains("--approval-mode=yolo",
      CliSessionManager.BuildDirectArgs("gemini", "oi", NoExtra));

  [Fact]
  public void Gemini_Yolo_NotDuplicated_WhenGateAlreadyAddedIt()
  {
    var args = CliSessionManager.BuildDirectArgs("gemini", "oi", new[] { "--approval-mode=yolo" });

    Assert.Single(args, a => a == "--approval-mode=yolo");
  }

  [Fact]
  public void LoginArgs_NeverIncludeAutoApproval()
  {
    Assert.DoesNotContain("--dangerously-skip-permissions", CliSessionManager.BuildLoginArgs("claude"));
    Assert.DoesNotContain("--allow-all-tools", CliSessionManager.BuildLoginArgs("copilot"));
    Assert.DoesNotContain("--approval-mode=yolo", CliSessionManager.BuildLoginArgs("gemini"));
  }
}
