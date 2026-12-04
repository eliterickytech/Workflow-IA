using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class CliPathDiscoveryServiceTests
{
  private readonly IPrerequisiteRepository _prerequisites = Substitute.For<IPrerequisiteRepository>();
  private readonly ICliExecutableResolver _executables = Substitute.For<ICliExecutableResolver>();
  private readonly IUserLlmGrants _grants = Substitute.For<IUserLlmGrants>();

  private CliPathDiscoveryService Sut() => new(_prerequisites, _executables, _grants);

  private void HavingGrantedClis(params string[] tools)
    => _grants.CliToolsForCurrentUserAsync(null, Arg.Any<CancellationToken>())
      .Returns(tools.ToHashSet(StringComparer.OrdinalIgnoreCase));

  private void HavingPrerequisites(params Prerequisite[] items)
  {
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Runtime, Arg.Any<CancellationToken>())
      .Returns(items.Where(item => item.Kind == EPrerequisiteKind.Runtime).ToList());
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(items.Where(item => item.Kind == EPrerequisiteKind.Cli).ToList());
  }

  /// <summary>A descoberta nao tem regra propria de escolha de binario: ela pergunta ao
  /// resolvedor unico. Era a existencia de uma segunda regra aqui (ordem de extensao) contra a
  /// do probe (ordem de diretorio) que fazia os dois discordarem sobre o mesmo copilot.</summary>
  [Fact]
  public async Task DiscoverAsync_ShouldDelegarAoResolvedorUnico()
  {
    HavingGrantedClis("copilot");
    HavingPrerequisites(Prerequisite.Create(
      key: "cli-copilot", kind: EPrerequisiteKind.Cli,
      detectCommand: "copilot --version", detectMatch: ".+", installCommand: "npm i -g x",
      cliTool: "copilot"));

    _executables.ResolveAsync("copilot", null)
      .Returns(new CliExecutable("copilot", @"C:\nvm4w\nodejs\copilot.cmd", ECliExecutableSource.Path));

    var result = await Sut().DiscoverAsync();

    var item = Assert.Single(result);
    Assert.Equal("copilot", item.Tool);
    Assert.Equal(@"C:\nvm4w\nodejs\copilot.cmd", item.Path);
    Assert.True(item.Found);
  }

  /// <summary>A descoberta reporta o que existe na MAQUINA: roda com userId null para nao
  /// devolver de volta o caminho que o proprio usuario ja cadastrou.</summary>
  [Fact]
  public async Task DiscoverAsync_ShouldIgnorarOCaminhoCadastradoDoUsuario()
  {
    HavingGrantedClis();
    HavingPrerequisites(Prerequisite.Create(
      key: "node-22", kind: EPrerequisiteKind.Runtime,
      detectCommand: "node -v", detectMatch: "^v2", installCommand: "x"));

    await Sut().DiscoverAsync();

    await _executables.Received(1).ResolveAsync("node", null);
    await _executables.DidNotReceive().ResolveAsync(Arg.Any<string>());
  }

  /// <summary>Uma CLI de LLM que o usuario nao recebeu nao e sequer procurada: sondar a
  /// maquina atras dela nao tem consumidor e gravaria caminho de provider nao concedido.
  /// Ferramenta de ambiente nao depende de concessao e continua sendo procurada.</summary>
  [Fact]
  public async Task DiscoverAsync_CliDeLlmNaoLiberada_ShouldSerIgnorada()
  {
    HavingGrantedClis("copilot");
    HavingPrerequisites(
      Prerequisite.Create(
        key: "cli-copilot", kind: EPrerequisiteKind.Cli,
        detectCommand: "copilot --version", detectMatch: ".+", installCommand: "x",
        cliTool: "copilot"),
      Prerequisite.Create(
        key: "cli-codex", kind: EPrerequisiteKind.Cli,
        detectCommand: "codex --version", detectMatch: ".+", installCommand: "x",
        cliTool: "codex"),
      Prerequisite.Create(
        key: "node-22", kind: EPrerequisiteKind.Runtime,
        detectCommand: "node -v", detectMatch: "^v2", installCommand: "x"));

    var result = await Sut().DiscoverAsync();

    Assert.Equal(["node", "copilot"], result.Select(item => item.Tool));
    await _executables.DidNotReceive().ResolveAsync("codex", Arg.Any<Guid?>());
  }

  [Fact]
  public async Task DiscoverAsync_QuandoNaoResolve_ShouldMarcarNaoEncontrado()
  {
    HavingGrantedClis("gemini");
    HavingPrerequisites(Prerequisite.Create(
      key: "cli-gemini", kind: EPrerequisiteKind.Cli,
      detectCommand: "gemini --version", detectMatch: ".+", installCommand: "x",
      cliTool: "gemini"));

    _executables.ResolveAsync("gemini", null).Returns((CliExecutable?)null);

    var item = Assert.Single(await Sut().DiscoverAsync());
    Assert.Null(item.Path);
    Assert.False(item.Found);
  }

  [Fact]
  public void DeriveBinary_UsesCliTool_ForCliItems()
  {
    var item = Prerequisite.Create(
      key: "cli-copilot", kind: EPrerequisiteKind.Cli,
      detectCommand: "copilot --version", detectMatch: ".+", installCommand: "npm i -g x",
      cliTool: "copilot");

    Assert.Equal("copilot", CliPathDiscoveryService.DeriveBinary(item));
  }

  [Fact]
  public void DeriveBinary_DerivesFromDetectFirstToken_ForRuntime()
  {
    var item = Prerequisite.Create(
      key: "node-22", kind: EPrerequisiteKind.Runtime,
      detectCommand: "node -v", detectMatch: "^v2", installCommand: "x");

    Assert.Equal("node", CliPathDiscoveryService.DeriveBinary(item));
  }

  [Fact]
  public void DeriveBinary_ReturnsNull_ForOsProbeCommands()
  {
    var item = Prerequisite.Create(
      key: "webview2", kind: EPrerequisiteKind.Runtime,
      detectCommand: "reg query \"HKLM\\...\" /v pv", detectMatch: ".+", installCommand: "x");

    Assert.Null(CliPathDiscoveryService.DeriveBinary(item));
  }
}
