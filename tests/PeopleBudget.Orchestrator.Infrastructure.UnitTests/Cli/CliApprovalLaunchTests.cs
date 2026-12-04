using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Cli;
using MsOptions = Microsoft.Extensions.Options.Options;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class CliApprovalLaunchTests
{
  private static CliApprovalLaunch Build(ApprovalLaunchOptions options)
    => new(MsOptions.Create(options));

  private static string NewWorkspace()
  {
    var dir = Path.Combine(Path.GetTempPath(), $"pb-ws-{Guid.NewGuid():N}");
    Directory.CreateDirectory(dir);
    return dir;
  }

  [Fact]
  public void EnvironmentFor_WithToken_InjectsApprovalToken()
  {
    var env = Build(new ApprovalLaunchOptions { Token = "s3cr3t" }).EnvironmentFor("claude");

    Assert.Equal("s3cr3t", env[CliApprovalLaunch.TokenEnvVar]);
  }

  [Fact]
  public void EnvironmentFor_NoToken_KeepsOnlyCliTool()
  {
    var env = Build(new ApprovalLaunchOptions { Token = null }).EnvironmentFor("claude");

    Assert.False(env.ContainsKey(CliApprovalLaunch.TokenEnvVar));
    Assert.Equal("claude", env[CliApprovalLaunch.CliToolEnvVar]);
  }

  /// <summary>
  /// A CLI lancada precisa chegar ao gate. Sem isso o hook reportava uma ferramenta fixa
  /// e a auditoria registrava aprovacao de codex, gemini ou copilot no nome da errada.
  /// </summary>
  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  public void EnvironmentFor_AnyCli_InjectsItsOwnName(string cliTool)
  {
    var env = Build(new ApprovalLaunchOptions { Token = "s3cr3t" }).EnvironmentFor(cliTool);

    Assert.Equal(cliTool, env[CliApprovalLaunch.CliToolEnvVar]);
  }

  [Fact]
  public void EnvironmentFor_MixedCaseCli_IsNormalized()
    => Assert.Equal(
      "gemini",
      Build(new ApprovalLaunchOptions()).EnvironmentFor("Gemini")[CliApprovalLaunch.CliToolEnvVar]);

  [Fact]
  public void EnvironmentFor_NoCliTool_IsEmpty()
    => Assert.Empty(Build(new ApprovalLaunchOptions { Token = null }).EnvironmentFor(""));

  [Theory]
  [InlineData("claude")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  public void ExtraArgsFor_OptInOff_IsEmpty(string cliTool)
    => Assert.Empty(Build(new ApprovalLaunchOptions { InjectToolGate = false }).ExtraArgsFor(cliTool, "C:/ws"));

  [Fact]
  public void ExtraArgsFor_OptInOn_UnknownCli_IsEmpty()
    => Assert.Empty(Build(new ApprovalLaunchOptions { InjectToolGate = true }).ExtraArgsFor("codex", "C:/ws"));

  [Fact]
  public void ExtraArgsFor_ClaudeOptIn_WritesSettingsFile_AndReturnsSettingsArg()
  {
    var launch = Build(new ApprovalLaunchOptions { InjectToolGate = true, HooksExecutablePath = "C:/tools/ma-hooks.dll" });

    var args = launch.ExtraArgsFor("claude", "C:/ws");

    Assert.Equal("--settings", args[0]);
    Assert.True(File.Exists(args[1]));
    try { Assert.Contains("tool_approval_gate", File.ReadAllText(args[1])); }
    finally { File.Delete(args[1]); }
  }

  [Fact]
  public void ExtraArgsFor_GeminiOptIn_WritesGeminiConfig_AndAddsYoloFlag()
  {
    var ws = NewWorkspace();
    try
    {
      var launch = Build(new ApprovalLaunchOptions { InjectToolGate = true, HooksExecutablePath = "C:/tools/ma-hooks.dll" });

      var args = launch.ExtraArgsFor("gemini", ws);

      Assert.Contains("--approval-mode=yolo", args);
      var configPath = Path.Combine(ws, ".gemini", "settings.json");
      Assert.True(File.Exists(configPath));
      var content = File.ReadAllText(configPath);
      Assert.Contains("BeforeTool", content);
      Assert.Contains("tool_approval_gate", content);
    }
    finally { Directory.Delete(ws, recursive: true); }
  }

  [Fact]
  public void ExtraArgsFor_CopilotOptIn_WritesCopilotConfig()
  {
    var ws = NewWorkspace();
    try
    {
      var launch = Build(new ApprovalLaunchOptions { InjectToolGate = true, HooksExecutablePath = "C:/tools/ma-hooks.dll" });

      var args = launch.ExtraArgsFor("copilot", ws);

      Assert.Empty(args);
      var configPath = Path.Combine(ws, ".github", "copilot", "settings.json");
      Assert.True(File.Exists(configPath));
      var content = File.ReadAllText(configPath);
      Assert.Contains("preToolUse", content);
      Assert.Contains("timeoutSec", content);
      Assert.Contains("tool_approval_gate", content);
    }
    finally { Directory.Delete(ws, recursive: true); }
  }

  [Fact]
  public void ExtraArgsFor_GeminiOptIn_DoesNotClobberExistingConfig()
  {
    var ws = NewWorkspace();
    try
    {
      var configPath = Path.Combine(ws, ".gemini", "settings.json");
      Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
      File.WriteAllText(configPath, "{\"existing\":true}");

      Build(new ApprovalLaunchOptions { InjectToolGate = true }).ExtraArgsFor("gemini", ws);

      Assert.Equal("{\"existing\":true}", File.ReadAllText(configPath));
    }
    finally { Directory.Delete(ws, recursive: true); }
  }

  [Fact]
  public void BuildClaudeSettingsJson_WiresPreToolUse()
  {
    var json = Build(new ApprovalLaunchOptions { HooksExecutablePath = "C:/tools/ma-hooks.dll", HookTimeoutMs = 180000 })
      .BuildClaudeSettingsJson("C:/ws");

    Assert.Contains("PreToolUse", json);
    Assert.Contains("tool_approval_gate", json);
    Assert.Contains("180000", json);
  }

  [Fact]
  public void BuildGeminiSettingsJson_WiresBeforeTool()
  {
    var json = Build(new ApprovalLaunchOptions { HooksExecutablePath = "C:/tools/ma-hooks.dll" })
      .BuildGeminiSettingsJson("C:/ws");

    Assert.Contains("BeforeTool", json);
    Assert.Contains("tool_approval_gate", json);
  }

  [Fact]
  public void BuildCopilotSettingsJson_WiresPreToolUse_WithTimeoutSec()
  {
    var json = Build(new ApprovalLaunchOptions { HooksExecutablePath = "C:/tools/ma-hooks.dll", HookTimeoutMs = 180000 })
      .BuildCopilotSettingsJson("C:/ws");

    Assert.Contains("preToolUse", json);
    Assert.Contains("timeoutSec", json);
    Assert.Contains("180", json);
    Assert.Contains("tool_approval_gate", json);
  }

  [Fact]
  public void BuildSettings_DefaultHooksPath_IsUnderWorkingDirectory()
  {
    var json = Build(new ApprovalLaunchOptions()).BuildClaudeSettingsJson("C:/ws");

    Assert.Contains("ma-hooks.dll", json);
    Assert.Contains(".ai", json);
  }
}
