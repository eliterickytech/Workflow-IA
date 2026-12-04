using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.UnitTests.Cli;

public class CliToolCatalogTests
{
  [Theory]
  [InlineData("anthropic", "claude")]
  [InlineData("claude", "claude")]
  [InlineData("ANTHROPIC", "claude")]
  [InlineData("openai", "codex")]
  [InlineData("codex", "codex")]
  [InlineData("google", "gemini")]
  [InlineData("gemini", "gemini")]
  [InlineData("kiro", "kiro")]
  [InlineData("kiro-cli", "kiro")]
  [InlineData("github", "copilot")]
  [InlineData("copilot", "copilot")]
  [InlineData(" anthropic ", "claude")]
  public void ByProviderName_ProviderConhecido_ShouldRetornarFerramenta(
    string providerName, string expectedTool)
  {
    var tool = CliToolCatalog.ByProviderName(providerName);

    Assert.NotNull(tool);
    Assert.Equal(expectedTool, tool!.ToolName);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("mistral")]
  [InlineData("azure")]
  public void ByProviderName_ProviderDesconhecido_ShouldRetornarNull(string? providerName)
  {
    Assert.Null(CliToolCatalog.ByProviderName(providerName));
  }

  [Theory]
  [InlineData("claude", "claude")]
  [InlineData("CODEX", "codex")]
  [InlineData("gemini", "gemini")]
  [InlineData("copilot", "copilot")]
  public void ByToolName_ToolConhecida_ShouldRetornarFerramenta(string toolName, string expectedTool)
  {
    var tool = CliToolCatalog.ByToolName(toolName);

    Assert.NotNull(tool);
    Assert.Equal(expectedTool, tool!.ToolName);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("cursor")]
  [InlineData("node")]
  public void ByToolName_ToolDesconhecida_ShouldRetornarNull(string? toolName)
  {
    Assert.Null(CliToolCatalog.ByToolName(toolName));
  }

  [Fact]
  public void LlmTools_ShouldConterOsCincoClis()
  {
    Assert.Equal(5, CliToolCatalog.LlmTools.Count);
    Assert.Equal(
      ["claude", "codex", "gemini", "copilot", "kiro"],
      CliToolCatalog.LlmTools.Select(tool => tool.ToolName));
  }

  [Theory]
  [InlineData("claude", "claude.exe")]
  [InlineData("copilot", "copilot.cmd")]
  [InlineData("kiro", "kiro-cli.exe")]
  [InlineData("codex", "codex.cmd")]
  public void BinaryCandidates_CliDeLlm_ShouldTerListaFechada(string tool, string expected)
  {
    Assert.Equal([expected], CliToolCatalog.BinaryCandidates(tool));
  }

  [Fact]
  public void BinaryCandidates_Gemini_ShouldAceitarExeECmdNessaOrdem()
  {
    Assert.Equal(["gemini.exe", "gemini.cmd"], CliToolCatalog.BinaryCandidates("gemini"));
  }

  [Fact]
  public void BinaryCandidates_FerramentaDeAmbiente_ShouldUsarExtensoesGenericas()
  {
    Assert.Equal(["node.exe", "node.cmd", "node.bat"], CliToolCatalog.BinaryCandidates("node"));
  }

  [Theory]
  [InlineData("copilot", @"C:\nvm4w\nodejs\copilot.cmd", true)]
  [InlineData("copilot", @"C:\Users\x\AppData\Roaming\Code\User\globalStorage\github.copilot-chat\copilotCli\copilot.bat", false)]
  [InlineData("copilot", @"C:\tools\copilot.exe", false)]
  [InlineData("claude", @"C:\tools\claude.exe", true)]
  [InlineData("claude", @"C:\tools\claude.cmd", false)]
  [InlineData("codex", @"C:\tools\codex.cmd", true)]
  [InlineData("codex", @"C:\tools\codex", false)]
  [InlineData("gemini", @"C:\tools\gemini.exe", true)]
  [InlineData("gemini", @"C:\tools\gemini.cmd", true)]
  [InlineData("gemini", @"C:\tools\gemini.bat", false)]
  public void IsAllowedBinary_CliDeLlm_ShouldAceitarSomenteOsBinariosOficiais(
    string tool, string path, bool expected)
  {
    Assert.Equal(expected, CliToolCatalog.IsAllowedBinary(tool, path));
  }

  [Theory]
  [InlineData(@"C:\Program Files\nodejs\node.exe")]
  [InlineData(@"C:\qualquer\coisa.bat")]
  public void IsAllowedBinary_FerramentaDeAmbiente_ShouldAceitarQualquerBinario(string path)
  {
    Assert.True(CliToolCatalog.IsAllowedBinary("node", path));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void IsAllowedBinary_CaminhoVazio_ShouldRecusar(string? path)
  {
    Assert.False(CliToolCatalog.IsAllowedBinary("copilot", path));
  }

  [Fact]
  public void DescribeAllowedBinaries_ShouldListarOsAceitos()
  {
    Assert.Equal("'copilot.cmd'", CliToolCatalog.DescribeAllowedBinaries("copilot"));
    Assert.Equal("'gemini.exe' ou 'gemini.cmd'", CliToolCatalog.DescribeAllowedBinaries("gemini"));
    Assert.Equal(string.Empty, CliToolCatalog.DescribeAllowedBinaries("node"));
  }
}
