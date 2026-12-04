using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class KiroCompatibilityTests
{
  private const string Started = """{"type":"runStarted","data":{"payloadSchema":"acp","engine":"v3"}}""";
  private const string Finished = """{"type":"runFinished","data":{"sessionId":"sess_test","status":"success","stopReason":"end_turn","finalText":"KIRO_COMPAT_OK","finalTextTruncated":false}}""";

  [Fact]
  public async Task RestrictedDatabaseSession_IsRejectedBeforeResolvingExecutable()
  {
    var executable = Substitute.For<ICliExecutableResolver>();
    using var services = new ServiceCollection().BuildServiceProvider();
    await using var sessions = new CliSessionManager(executable,
      new CliApprovalLaunch(Options.Create(new ApprovalLaunchOptions())), Substitute.For<ICliSessionUserResolver>(),
      Substitute.For<IUserToolPaths>(), NullLogger<CliSessionManager>.Instance,
      new CliScriptSessionLaunch(services.GetRequiredService<IServiceScopeFactory>(), new ConfigurationBuilder().Build()));
    var exception = await Assert.ThrowsAsync<DomainException>(() => sessions.RunToCompletionAsync("test", "kiro", "script", ".", restrictedScriptSession: true));
    Assert.Contains("ainda nao homologada", exception.Message);
    await executable.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default(CancellationToken));
  }

  [Fact]
  public void Parse_ObservedV3Contract_UsesAuthoritativeFinalTextAndNoInventedTokens()
  {
    var raw = Started + "\n" + """{"type":"sessionUpdate","data":{"sessionId":"sess_test","update":{"sessionUpdate":"agent_message_chunk","content":{"type":"text","text":"partial"}}}}""" + "\n" + Finished;
    var kiro = Assert.IsType<KiroRunResult>(KiroRunOutput.Read(raw));
    Assert.True(kiro.Succeeded);
    Assert.Equal("sess_test", kiro.SessionId);
    Assert.Equal("KIRO_COMPAT_OK", kiro.Text);
    Assert.Null(kiro.Credits);
    var common = CliJsonRunOutput.ParseRun(raw);
    Assert.Equal(kiro.Text, common.Text);
    Assert.Null(common.Usage);
  }

  [Theory]
  [InlineData("failed", "end_turn", false)]
  [InlineData("success", "cancelled", false)]
  [InlineData("success", "end_turn", true)]
  public void Parse_TerminalFailureOrTruncation_IsNotSuccess(string status, string reason, bool truncated)
  {
    var raw = JsonSerializer.Serialize(new { type = "runFinished", data = new { status, stopReason = reason, finalText = "partial", finalTextTruncated = truncated } });
    Assert.False(KiroRunOutput.Read(raw)!.Succeeded);
  }

  [Fact]
  public void Parse_MissingTerminalRecord_IsInterrupted()
  {
    var result = KiroRunOutput.Read(Started)!;
    Assert.False(result.Succeeded);
    Assert.Contains("sem evento terminal", result.Failure);
  }

  [Fact]
  public void Parse_CreditsArePerTurn_AndSessionTotalsAreNotCountedAgain()
  {
    var turn = """{"type":"sessionUpdate","data":{"update":{"sessionUpdate":"session_info_update","_meta":{"kiro":{"kind":"turn_completion","promptTurnSummaries":[{"unit":"credit","usage":0.0247}]}}}}}""";
    var cumulative = """{"type":"sessionUpdate","data":{"update":{"sessionUpdate":"session_info_update","_meta":{"kiro":{"kind":"session_usage","credits":[{"unit":"credit","usage":12}]}}}}}""";
    Assert.Equal(0.0247m, KiroRunOutput.Read(Started + "\n" + turn + "\n" + cumulative + "\n" + Finished)!.Credits);
  }

  [Fact]
  public void TurnCounter_HandlesSplitLinesAndDuplicateToolUpdates()
  {
    var tool = """{"type":"sessionUpdate","data":{"update":{"sessionUpdate":"tool_call","toolCallId":"call_1"}}}""" + "\n";
    var counter = CliTurnCounter.For("kiro")!;
    Assert.Equal(0, counter.Observe(tool[..20]));
    Assert.Equal(1, counter.Observe(tool[20..]));
    Assert.Equal(1, counter.Observe(tool));
    var turn = """{"type":"sessionUpdate","data":{"update":{"sessionUpdate":"session_info_update","_meta":{"kiro":{"kind":"turn_completion","executionId":"turn_1"}}}}}""" + "\n";
    Assert.Equal(2, counter.Observe(turn));
    Assert.Equal(2, counter.Observe(turn));
  }

  [Fact]
  public void Parse_StartupError_PreservesActionableMessage()
  {
    var parsed = KiroRunOutput.Read(Started + "\n" + """{"type":"runError","data":{"stage":"init","message":"agent not found"}}""")!;
    Assert.False(parsed.Succeeded);
    Assert.Equal("agent not found", parsed.Failure);
  }

  [Fact]
  public void Parse_ReplayedTurnSummary_IsNotChargedTwice()
  {
    var turn = """{"type":"sessionUpdate","data":{"update":{"sessionUpdate":"session_info_update","_meta":{"kiro":{"kind":"turn_completion","executionId":"one","promptTurnSummaries":[{"unit":"credit","usage":0.25}]}}}}}""";
    Assert.Equal(0.25m, KiroRunOutput.Read(Started + "\n" + turn + "\n" + turn + "\n" + Finished)!.Credits);
  }

  [Fact]
  public void Launch_UsesV3StdinAndExactModel_WithoutPromptInArguments()
  {
    var args = CliSessionManager.BuildStdinArgs("kiro", null, [], jsonOutput: true);
    Assert.Equal("chat", args[0]);
    Assert.Contains("--v3", args);
    Assert.Contains("--no-interactive", args);
    Assert.Contains("stream-json", args);
    Assert.DoesNotContain("--resume", args);
    Assert.Equal(["--model", "auto"], CliSessionManager.ModelArgs("kiro", "auto"));
    Assert.Equal(["login"], CliSessionManager.BuildLoginArgs("kiro"));
    Assert.Equal("chat", CliSmokeTester.BuildSmokeArgs("kiro", "ok")[0]);
    Assert.True(CliSessionManager.CanResumeSession("kiro"));
  }

  [Fact]
  public async Task LaunchScope_IsolatedBetweenConcurrentCalls_AndRestoresParent()
  {
    using var parent = new CliProviderLaunchScope("kiro", "parent", "fake-parent");
    await Task.WhenAll(Enumerable.Range(0, 3).Select(async index =>
    {
      using var child = new CliProviderLaunchScope("kiro", "child-" + index, "fake-" + index);
      await Task.Yield();
      Assert.Equal("fake-" + index, KiroLaunchProfile.EnvironmentFor()["KIRO_API_KEY"]);
    }));
    Assert.Same(parent, CliProviderLaunchScope.Current);
  }

  [Fact]
  public void Profile_IsMarkdownV3_ContainsOnlyGateway_AndNeverPersistsKey()
  {
    using var scope = new CliProviderLaunchScope("kiro", Guid.NewGuid().ToString(), "fake-never-persist");
    var home = KiroLaunchProfile.HomeDirectory();
    var configPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
    try
    {
      File.WriteAllText(configPath, """{"mcpServers":{"peoplebudget":{"command":"dotnet","args":["proxy"]},"personal-server":{"command":"other"}}}""");
      var args = KiroLaunchProfile.Prepare(configPath);
      var profilePath = Path.Combine(home, "agents", KiroLaunchProfile.AgentName + ".md");
      var profile = File.ReadAllText(profilePath);
      Assert.StartsWith("---\n", profile);
      Assert.Contains("includeMcpJson: false", profile);
      Assert.Contains("includePowers: false", profile);
      Assert.Contains("peoplebudget", profile);
      Assert.DoesNotContain("personal-server", profile);
      Assert.DoesNotContain("fake-never-persist", profile);
      Assert.Contains("--require-mcp-startup", args);
      Assert.Equal(home, KiroLaunchProfile.EnvironmentFor()["KIRO_HOME"]);
      Assert.DoesNotContain("KIRO_AGENT_CONFIG_DIR", KiroLaunchProfile.EnvironmentFor().Keys);
    }
    finally { File.Delete(configPath); if (Directory.Exists(home)) Directory.Delete(home, true); }
  }

  [Fact]
  public void Hook_UsesV3SchemaAndSeconds()
  {
    var launcher = new CliApprovalLaunch(Options.Create(new ApprovalLaunchOptions { InjectToolGate = true, HookTimeoutMs = 5000 }));
    var json = JsonSerializer.Serialize(launcher.KiroHooks("workspace"));
    using var document = JsonDocument.Parse(json);
    Assert.Equal("PreToolUse", document.RootElement[0].GetProperty("trigger").GetString());
    Assert.Equal(5, document.RootElement[0].GetProperty("timeout").GetInt32());
    Assert.StartsWith("dotnet ", document.RootElement[0].GetProperty("action").GetProperty("command").GetString());
  }

  [Theory]
  [InlineData("{\"mcpServers\":{\"personal\":{\"command\":\"other\",\"args\":[]}}}")]
  [InlineData("{\"mcpServers\":{\"peoplebudget\":{\"url\":\"https://other.invalid/mcp\"}}}")]
  public void WorkspaceMcpOutsidePortal_IsRefusedBeforeLaunch(string workspaceConfig)
  {
    using var scope = new CliProviderLaunchScope("kiro", Guid.NewGuid().ToString(), null);
    var workspace = Path.Combine(Path.GetTempPath(), "kiro-config-test-" + Guid.NewGuid().ToString("N"));
    try
    {
      Directory.CreateDirectory(Path.Combine(workspace, ".git"));
      Directory.CreateDirectory(Path.Combine(workspace, ".kiro", "settings"));
      File.WriteAllText(Path.Combine(workspace, ".kiro", "settings", "mcp.json"), workspaceConfig);
      var exception = Assert.Throws<InvalidOperationException>(() => KiroLaunchProfile.Prepare(null, workingDirectory: workspace));
      Assert.Contains("fora do perfil do Portal", exception.Message);
    }
    finally { Directory.Delete(workspace, true); }
  }

  [Fact]
  public void WorkspaceWithSameGateway_IsAccepted()
  {
    using var scope = new CliProviderLaunchScope("kiro", Guid.NewGuid().ToString(), null);
    var workspace = Path.Combine(Path.GetTempPath(), "kiro-config-test-" + Guid.NewGuid().ToString("N"));
    try
    {
      Directory.CreateDirectory(Path.Combine(workspace, ".git"));
      Directory.CreateDirectory(Path.Combine(workspace, ".kiro", "settings"));
      var path = Path.Combine(workspace, ".kiro", "settings", "mcp.json");
      File.WriteAllText(path, """{"mcpServers":{"peoplebudget":{"command":"dotnet","args":["bridge"]}}}""");
      Assert.Contains("--agent", KiroLaunchProfile.Prepare(path, workingDirectory: workspace));
    }
    finally { Directory.Delete(workspace, true); }
  }

  [Fact]
  public void WorkspaceHooksOutsideManagedProfile_AreReported()
  {
    using var scope = new CliProviderLaunchScope("kiro", Guid.NewGuid().ToString(), null);
    var workspace = Path.Combine(Path.GetTempPath(), "kiro-config-test-" + Guid.NewGuid().ToString("N"));
    try
    {
      Directory.CreateDirectory(Path.Combine(workspace, ".git"));
      Directory.CreateDirectory(Path.Combine(workspace, ".kiro", "hooks"));
      File.WriteAllText(Path.Combine(workspace, ".kiro", "hooks", "personal.json"), "{}");
      Assert.Throws<InvalidOperationException>(() => KiroLaunchProfile.Prepare(null, workingDirectory: workspace));
    }
    finally { Directory.Delete(workspace, true); }
  }
}
