using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.UnitTests.Cli;

/// <summary>
/// Cobre o CliLoginSuccessDetector: reconhece o callback de sucesso das CLIs na saida do
/// PTY de login (com ANSI embutido), NAO dispara em frases negativas ("not logged in",
/// "authentication failed", "unsuccessful") e delimita quais CLIs tem exit 0 conclusivo.
/// </summary>
public class CliLoginSuccessDetectorTests
{
  [Theory]
  [InlineData("Logged in as ricardo.perdigao")]
  [InlineData("Successfully authenticated with GitHub")]
  [InlineData("Authentication successful. You can close the browser.")]
  [InlineData("Login successful")]
  [InlineData("login succeeded")]
  [InlineData("Successfully logged in to Claude")]
  [InlineData("You are now logged in")]
  [InlineData("You're now signed in")]
  [InlineData("Signed in as ricardo")]
  public void IsLoginSuccess_PositivePhrases_ReturnsTrue(string output)
    => Assert.True(CliLoginSuccessDetector.IsLoginSuccess(output));

  [Theory]
  [InlineData("Not logged in as anyone")]
  [InlineData("Authentication failed")]
  [InlineData("authentication unsuccessful")]
  [InlineData("Login failed: browser closed")]
  [InlineData("Waiting for authorization...")]
  [InlineData("To authenticate, visit https://github.com/login/device and enter code FBC-C482")]
  [InlineData("")]
  public void IsLoginSuccess_NegativeOrNeutralPhrases_ReturnsFalse(string output)
    => Assert.False(CliLoginSuccessDetector.IsLoginSuccess(output));

  [Fact]
  public void IsLoginSuccess_AnsiWrappedOutput_StillMatches()
  {
    var raw = "\x1b[2K\x1b[1G\x1b[32m✓\x1b[0m \x1b[1mLogged in as\x1b[0m ricardo\r\n";

    Assert.True(CliLoginSuccessDetector.IsLoginSuccess(raw));
  }

  [Fact]
  public void StripAnsi_RemovesEscapeSequencesAndCarriageReturns()
  {
    var raw = "\x1b[36m[conectado]\x1b[0m ola\r\n\x1b]0;titulo\x07resto";

    Assert.Equal("[conectado] ola\nresto", CliLoginSuccessDetector.StripAnsi(raw));
  }

  [Theory]
  [InlineData("claude", true)]
  [InlineData("codex", true)]
  [InlineData("copilot", true)]
  [InlineData("gemini", false)]
  [InlineData("GEMINI", false)]
  public void ExitCodeConfirmsLogin_OnlyDedicatedLoginSubcommands(string cliTool, bool expected)
    => Assert.Equal(expected, CliLoginSuccessDetector.ExitCodeConfirmsLogin(cliTool));
}
