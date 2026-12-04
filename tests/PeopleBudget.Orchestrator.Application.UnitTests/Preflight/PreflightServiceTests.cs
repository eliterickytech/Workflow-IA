using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Preflight;

/// <summary>Cobre PreflightService: deteccao da base runtime por regex do catalogo,
/// o veredito funcional da Fase 1 (status vs smoke) e o gate ancorado na LLM
/// DEFAULT (obrigatoria e funcional). O smoke test roda apenas para o provider default.</summary>
public class PreflightServiceTests
{
  private readonly IPrerequisiteRepository _prerequisites = Substitute.For<IPrerequisiteRepository>();
  private readonly IShellCommandRunner _shell = Substitute.For<IShellCommandRunner>();
  private readonly ILlmProviderReadinessService _readiness = Substitute.For<ILlmProviderReadinessService>();
  private readonly ICliSmokeTester _smoke = Substitute.For<ICliSmokeTester>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private UserAggregate? _user;

  private PreflightService NewService() =>
    new(_prerequisites, _shell, _readiness, _smoke, _currentUser, _users);

  private static Prerequisite Runtime(string key, string detect, string match, string install, int order) =>
    Prerequisite.Create(key, EPrerequisiteKind.Runtime, detect, match, install, order: order);

  private static Prerequisite Cli(string key, string providerName, string cliTool,
    EPrerequisiteAuthProbe probe, string? smoke = null) =>
    Prerequisite.Create(key, EPrerequisiteKind.Cli, $"{cliTool} --version", ".+",
      $"npm install -g {key}", probe, providerName: providerName, cliTool: cliTool, smokePrompt: smoke);

  private void SetupUserWithRegistered(params AiProviderId[] registered) =>
    SetupUser(defaultId: null, registered);

  private void SetupUser(AiProviderId? defaultId, params AiProviderId[] registered)
  {
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "u@x.com", "hash", null, "User");
    membership.SetLlmProviders(registered.Select(id => UserLlmProviderRef.Create(id)));
    var user = UserAggregate.CreateWithMembership(membership);
    if (defaultId is not null)
      user.SetDefaultLlmProvider(defaultId);

    _user = user;
    _currentUser.UserId.Returns(Guid.NewGuid());
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
  }

  private void MarkDefaultCliReady(AiProviderId providerId, bool installed = true, bool? authenticated = true)
    => _user!.Projects.First().LlmProviders
      .First(reference => reference.LlmProviderId.Value == providerId.Value)
      .SetReadiness(installed, authenticated, null);

  [Fact]
  public async Task GetGate_Locked_WhenNonAdmin_AndDefaultNotCliReady()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUser(defaultId: providerId, providerId);
    MarkDefaultCliReady(providerId, installed: true, authenticated: false);
    _currentUser.IsProjectAdmin.Returns(false);
    _currentUser.IsGlobalAdmin.Returns(false);

    var gate = await NewService().GetGateAsync(null);

    Assert.False(gate.Ready);
    Assert.False(gate.Exempt);
    Assert.True(gate.Locked);
  }

  [Fact]
  public async Task GetGate_NotLocked_WhenAdmin_EvenIfNotReady()
  {
    SetupUserWithRegistered();
    _currentUser.IsProjectAdmin.Returns(true);

    var gate = await NewService().GetGateAsync(null);

    Assert.False(gate.Ready);
    Assert.True(gate.Exempt);
    Assert.False(gate.Locked);
  }

  [Fact]
  public async Task GetGate_Ready_FromSnapshot_WithoutRunningSmoke()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUser(defaultId: providerId, providerId);
    MarkDefaultCliReady(providerId, installed: true, authenticated: true);
    _currentUser.IsProjectAdmin.Returns(false);

    var gate = await NewService().GetGateAsync(null);

    Assert.True(gate.Ready);
    Assert.False(gate.Locked);
    await _smoke.DidNotReceive().SmokeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetGate_NeedsPathDiscovery_TrueWithoutPaths_FalseWithPaths()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUser(defaultId: providerId, providerId);
    MarkDefaultCliReady(providerId);
    _currentUser.IsProjectAdmin.Returns(false);

    var before = await NewService().GetGateAsync(null);
    Assert.True(before.NeedsPathDiscovery);
    Assert.True(before.Ready);

    _user!.SetResolvedToolPaths(new Dictionary<string, string> { ["copilot"] = @"C:\x\copilot.cmd" });
    var after = await NewService().GetGateAsync(null);
    Assert.False(after.NeedsPathDiscovery);
  }

  [Fact]
  public async Task GetBaseStatus_MatchesRegex_AndFlagsInstallable()
  {
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Runtime, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite>
      {
        Runtime("dotnet-sdk-9", "dotnet --list-sdks", "^9\\.", "", 10),
        Runtime("node-22", "node -v", "^v(2[2-9]|[3-9][0-9])\\.", "install-node", 20)
      });

    _shell.RunAsync("dotnet --list-sdks", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
      .Returns(new ShellCommandResult(0, "8.0.404 [C:\\Program Files\\dotnet\\sdk]", string.Empty));
    _shell.RunAsync("node -v", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
      .Returns(new ShellCommandResult(0, "v22.11.0", string.Empty));

    var result = await NewService().GetBaseStatusAsync();

    var dotnet = result.Items.Single(i => i.Key == "dotnet-sdk-9");
    var node = result.Items.Single(i => i.Key == "node-22");

    Assert.False(dotnet.Present);
    Assert.False(dotnet.Installable);
    Assert.True(node.Present);
    Assert.True(node.Installable);
    Assert.False(result.AllPresent);
  }

  [Fact]
  public async Task GetBaseStatus_AllPresent_WhenEveryRegexMatches()
  {
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Runtime, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite> { Runtime("node-22", "node -v", "^v22\\.", "install-node", 20) });
    _shell.RunAsync("node -v", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
      .Returns(new ShellCommandResult(0, "v22.11.0", string.Empty));

    var result = await NewService().GetBaseStatusAsync();

    Assert.True(result.AllPresent);
  }

  [Fact]
  public async Task GetUserReadiness_StatusAuthenticated_IsFunctional()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUserWithRegistered(providerId);

    _readiness.ListAsync(null, Arg.Any<CancellationToken>()).Returns(new List<LlmProviderReadinessDto>
    {
      new(providerId.Value.ToString(), "Anthropic", "Anthropic", "claude",
        ApiKeyReady: false, CliInstalled: true, CliAuthenticated: true, CliDetail: null)
    });
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite> { Cli("cli-claude", "anthropic", "claude", EPrerequisiteAuthProbe.Status) });

    var result = await NewService().GetUserReadinessAsync(null);

    var provider = Assert.Single(result.Providers);
    Assert.True(provider.Functional);
    Assert.True(provider.IsRegistered);
    Assert.True(result.HasFunctionalProvider);
    await _smoke.DidNotReceive().SmokeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetUserReadiness_DefaultNotVerifiable_FallsBackToSmoke_AndIsReady()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUser(defaultId: providerId, providerId);

    _readiness.ListAsync(null, Arg.Any<CancellationToken>()).Returns(new List<LlmProviderReadinessDto>
    {
      new(providerId.Value.ToString(), "GitHub Copilot", "GitHub Copilot", "copilot",
        ApiKeyReady: false, CliInstalled: true, CliAuthenticated: null, CliDetail: null)
    });
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite>
      {
        Cli("cli-copilot", "github", "copilot", EPrerequisiteAuthProbe.Smoke, "responda apenas OK")
      });
    _smoke.SmokeAsync("copilot", "responda apenas OK", Arg.Any<CancellationToken>()).Returns(true);

    var result = await NewService().GetUserReadinessAsync(null);

    var provider = Assert.Single(result.Providers);
    Assert.True(provider.IsDefault);
    Assert.True(provider.Functional);
    Assert.True(result.DefaultConfigured);
    Assert.True(result.DefaultFunctional);
    Assert.True(result.Ready);
    await _smoke.Received(1).SmokeAsync("copilot", "responda apenas OK", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetUserReadiness_NonDefaultNotVerifiable_SkipsSmoke_StaysUnknown()
  {
    var defaultProvider = AiProviderId.CreateNew();
    var otherProvider = AiProviderId.CreateNew();
    SetupUser(defaultId: defaultProvider, defaultProvider, otherProvider);

    _readiness.ListAsync(null, Arg.Any<CancellationToken>()).Returns(new List<LlmProviderReadinessDto>
    {
      new(defaultProvider.Value.ToString(), "Anthropic", "Anthropic", "claude",
        ApiKeyReady: false, CliInstalled: true, CliAuthenticated: true, CliDetail: null),
      new(otherProvider.Value.ToString(), "GitHub Copilot", "GitHub Copilot", "copilot",
        ApiKeyReady: false, CliInstalled: true, CliAuthenticated: null, CliDetail: null)
    });
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite>
      {
        Cli("cli-claude", "anthropic", "claude", EPrerequisiteAuthProbe.Status),
        Cli("cli-copilot", "github", "copilot", EPrerequisiteAuthProbe.Smoke, "responda apenas OK")
      });

    var result = await NewService().GetUserReadinessAsync(null);

    var copilot = result.Providers.Single(provider => provider.CliTool == "copilot");
    Assert.Null(copilot.Functional);
    Assert.True(result.Ready);
    await _smoke.DidNotReceive().SmokeAsync("copilot", Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetUserReadiness_NoDefault_IsNotReady_EvenWithFunctionalProvider()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUserWithRegistered(providerId);

    _readiness.ListAsync(null, Arg.Any<CancellationToken>()).Returns(new List<LlmProviderReadinessDto>
    {
      new(providerId.Value.ToString(), "Anthropic", "Anthropic", "claude",
        ApiKeyReady: false, CliInstalled: true, CliAuthenticated: true, CliDetail: null)
    });
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite> { Cli("cli-claude", "anthropic", "claude", EPrerequisiteAuthProbe.Status) });

    var result = await NewService().GetUserReadinessAsync(null);

    Assert.True(result.HasFunctionalProvider);
    Assert.False(result.DefaultConfigured);
    Assert.Null(result.DefaultFunctional);
    Assert.False(result.Ready);
  }

  [Fact]
  public async Task GetUserReadiness_DefaultAuthenticatedFalse_IsNotReady()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUser(defaultId: providerId, providerId);

    _readiness.ListAsync(null, Arg.Any<CancellationToken>()).Returns(new List<LlmProviderReadinessDto>
    {
      new(providerId.Value.ToString(), "Codex", "Codex", "codex",
        ApiKeyReady: false, CliInstalled: true, CliAuthenticated: false, CliDetail: "sessao nao autenticada")
    });
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite> { Cli("cli-codex", "openai", "codex", EPrerequisiteAuthProbe.Status) });

    var result = await NewService().GetUserReadinessAsync(null);

    Assert.True(result.DefaultConfigured);
    Assert.False(result.DefaultFunctional);
    Assert.False(result.Ready);
    await _smoke.DidNotReceive().SmokeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetUserReadiness_CliNotInstalled_NotFunctional_NoSmoke()
  {
    var providerId = AiProviderId.CreateNew();
    SetupUserWithRegistered(providerId);

    _readiness.ListAsync(null, Arg.Any<CancellationToken>()).Returns(new List<LlmProviderReadinessDto>
    {
      new(providerId.Value.ToString(), "Gemini", "Gemini", "gemini",
        ApiKeyReady: false, CliInstalled: false, CliAuthenticated: null, CliDetail: "nao instalada")
    });
    _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, Arg.Any<CancellationToken>())
      .Returns(new List<Prerequisite>
      {
        Cli("cli-gemini", "google", "gemini", EPrerequisiteAuthProbe.Smoke, "responda apenas OK")
      });

    var result = await NewService().GetUserReadinessAsync(null);

    var provider = Assert.Single(result.Providers);
    Assert.False(provider.Functional);
    Assert.False(result.HasFunctionalProvider);
    await _smoke.DidNotReceive().SmokeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }
}
