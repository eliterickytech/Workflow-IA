using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>Cobre o InstallerService: resolucao de placeholders, persistencia do PATH
/// no sucesso e tratamento de nao-encontrado/falha.</summary>
public class InstallerServiceTests
{
  private readonly IPrerequisiteRepository _prerequisites = Substitute.For<IPrerequisiteRepository>();
  private readonly IShellCommandRunner _shell = Substitute.For<IShellCommandRunner>();
  private readonly IUserToolPaths _userToolPaths = Substitute.For<IUserToolPaths>();

  private InstallerService NewService() =>
    new(_prerequisites, _shell, _userToolPaths, NullLogger<InstallerService>.Instance);

  [Fact]
  public async Task Install_UnknownKey_ReturnsFailure()
  {
    _prerequisites.GetByKeyAsync("missing", Arg.Any<CancellationToken>()).Returns((Prerequisite?)null);

    var result = await NewService().InstallAsync("missing");

    Assert.False(result.Success);
    Assert.Contains("nao encontrado", result.Detail);
    await _shell.DidNotReceive().RunAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Install_Success_PersistsPath_AndResolvesPlaceholders()
  {
    var prereq = Prerequisite.Create(
      "node-check", EPrerequisiteKind.Runtime, "node -v", "^v22",
      "echo {LocalAppData}", order: 20);
    _prerequisites.GetByKeyAsync("node-check", Arg.Any<CancellationToken>()).Returns(prereq);

    string? capturedCommand = null;
    _shell.RunAsync(Arg.Do<string>(c => capturedCommand = c), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
      .Returns(new ShellCommandResult(0, "done", string.Empty));

    var result = await NewService().InstallAsync("node-check");

    Assert.True(result.Success);
    Assert.NotNull(capturedCommand);
    Assert.DoesNotContain("{LocalAppData}", capturedCommand);
    _userToolPaths.Received(1).EnsurePersistedOnUserPath();
  }

  [Fact]
  public async Task Install_ShellFailure_DoesNotPersistPath()
  {
    var prereq = Prerequisite.Create(
      "cli-copilot", EPrerequisiteKind.Cli, "copilot --version", ".+",
      "npm install -g @github/copilot", EPrerequisiteAuthProbe.Smoke,
      providerName: "github", cliTool: "copilot", order: 120);
    _prerequisites.GetByKeyAsync("cli-copilot", Arg.Any<CancellationToken>()).Returns(prereq);

    _shell.RunAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
      .Returns(new ShellCommandResult(1, string.Empty, "npm ERR!"));

    var result = await NewService().InstallAsync("cli-copilot");

    Assert.False(result.Success);
    Assert.Contains("npm ERR!", result.Detail);
    _userToolPaths.DidNotReceive().EnsurePersistedOnUserPath();
  }
}
