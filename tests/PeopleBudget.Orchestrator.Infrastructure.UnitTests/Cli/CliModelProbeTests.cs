using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Cobre a sonda de modelo nos caminhos que NAO spawnam processo (os que spawnam dependem
/// da CLI instalada e nao cabem em teste unitario) e a leitura da saida, que e onde mora o
/// risco: confundir erro de outra natureza com modelo invalido bloquearia execucao boa.
/// </summary>
public class CliModelProbeTests
{
  private readonly ICliExecutableResolver _executables = Substitute.For<ICliExecutableResolver>();
  private readonly IUserToolPaths _userToolPaths = Substitute.For<IUserToolPaths>();

  private CliModelProbe NewProbe() =>
    new(_executables, _userToolPaths, NullLogger<CliModelProbe>.Instance);

  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("gemini")]
  public async Task Probe_CliQueNaoRecebeAFlagDeModelo_DevolveNaoVerificavel(string cliTool)
  {
    var validation = await NewProbe().ProbeAsync(cliTool, "claude-opus-5");

    Assert.Null(validation.Accepted);
    await _executables.DidNotReceive().ResolveAsync(Arg.Any<string>());
  }

  [Fact]
  public async Task Probe_CliSemBinarioResolvido_DevolveNaoVerificavel()
  {
    _executables.ResolveAsync("copilot").Returns((CliExecutable?)null);

    var validation = await NewProbe().ProbeAsync("copilot", "gpt-5-mini");

    Assert.Null(validation.Accepted);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task Probe_ModeloNaoInformado_DevolveNaoVerificavel(string model)
  {
    var validation = await NewProbe().ProbeAsync("copilot", model);

    Assert.Null(validation.Accepted);
  }

  [Fact]
  public void IsModelRejection_MensagemDoCopilot_EhRecusa()
  {
    Assert.True(CliModelProbe.IsModelRejection(
      "Error: Model \"gpt-5-mini\" from --model flag is not available.", "gpt-5-mini"));
  }

  [Fact]
  public void IsModelRejection_MensagemDoClaude_EhRecusa()
  {
    Assert.True(CliModelProbe.IsModelRejection(
      "There's an issue with the selected model (fable-9). It may not exist or you may not "
      + "have access to it.", "fable-9"));
  }

  [Fact]
  public void IsModelRejection_ErroDeOutraNatureza_NaoEhRecusa()
  {
    Assert.False(CliModelProbe.IsModelRejection(
      "Error: not logged in. Run 'copilot login' first.", "gpt-5-mini"));
  }

  [Fact]
  public void IsModelRejection_MarcaSemONomeDoModelo_NaoEhRecusa()
  {
    Assert.False(CliModelProbe.IsModelRejection(
      "Error: tool 'bash' is not supported in this environment.", "gpt-5-mini"));
  }

  [Fact]
  public void IsModelRejection_SaidaVazia_NaoEhRecusa()
  {
    Assert.False(CliModelProbe.IsModelRejection("", "gpt-5-mini"));
  }

  [Fact]
  public void Summarize_UsaAPrimeiraLinhaUtil()
  {
    Assert.Equal(
      "Error: Model \"gpt-5-mini\" from --model flag is not available.",
      CliModelProbe.Summarize(
        "\n\n  Error: Model \"gpt-5-mini\" from --model flag is not available.\nstack trace"));
  }

  [Fact]
  public void Summarize_SaidaVazia_ExplicaQueNaoHouveMotivo()
  {
    Assert.Equal("a CLI nao explicou o motivo.", CliModelProbe.Summarize("   "));
  }
}
