using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Integracao de LAUNCH do gate de aprovacao (RIC-88 T12/T12b): produz o ambiente e a fiacao do hook
/// <c>tool_approval_gate</c> para a CLI lancada (Claude/Gemini/Copilot). O env <c>PB_APPROVAL_TOKEN</c>
/// e injetado sempre que ha token (baixo risco, agnostico de CLI); a fiacao do hook nos settings da
/// CLI e opt-in (<see cref="ApprovalLaunchOptions.InjectToolGate"/>). O MESMO hook serve as tres CLIs:
/// o ma-hooks ja normaliza os payloads (tool_name/tool_input e toolName/toolArgs) e o deny por exit 2
/// e o denominador comum (Claude bloqueia, Gemini BeforeTool bloqueia, Copilot nega em exit != 0).
/// </summary>
public sealed class CliApprovalLaunch
{
  public const string TokenEnvVar = "PB_APPROVAL_TOKEN";

  /// <summary>
  /// Qual CLI esta sendo lancada. O hook devolve esse valor ao gate para que decisao e
  /// auditoria saibam QUAL ferramenta pediu a aprovacao. Antes disso o adapter reportava
  /// <c>claude</c> fixo e toda aprovacao vinda de codex, gemini ou copilot chegava
  /// etiquetada errada — um dado errado no registro, nao so um rotulo feio.
  /// </summary>
  public const string CliToolEnvVar = "PB_CLI_TOOL";

  private const string GateSubcommand = "tool_approval_gate";

  private readonly ApprovalLaunchOptions _options;

  public CliApprovalLaunch(IOptions<ApprovalLaunchOptions> options)
  {
    _options = options.Value;
  }

  /// <summary>
  /// Variaveis a adicionar ao ambiente do processo da CLI: <c>PB_APPROVAL_TOKEN</c> quando
  /// ha token e <c>PB_CLI_TOOL</c> com a ferramenta lancada. As duas sao agnosticas de CLI —
  /// o hook e o mesmo para as quatro, e e ele quem devolve a identificacao ao gate.
  /// </summary>
  public IReadOnlyDictionary<string, string> EnvironmentFor(string cliTool)
  {
    var environment = new Dictionary<string, string>(StringComparer.Ordinal);
    if (!string.IsNullOrWhiteSpace(_options.Token))
      environment[TokenEnvVar] = _options.Token!;
    if (!string.IsNullOrWhiteSpace(cliTool))
      environment[CliToolEnvVar] = cliTool.Trim().ToLowerInvariant();
    return environment;
  }

  /// <summary>
  /// Argumentos extras da CLI e (efeito colateral) materializacao do config do hook. Com opt-in:
  /// Claude recebe <c>--settings &lt;temp&gt;</c>; Gemini recebe <c>--approval-mode=yolo</c> e o hook em
  /// <c>&lt;cwd&gt;/.gemini/settings.json</c>; Copilot recebe o hook em <c>&lt;cwd&gt;/.github/copilot/settings.json</c>.
  /// Sem opt-in (ou CLI nao suportada), vazio e invocacao inalterada. Nunca sobrescreve config existente.
  /// </summary>
  public IReadOnlyList<string> ExtraArgsFor(string cliTool, string workingDirectory)
  {
    if (!_options.InjectToolGate)
      return Array.Empty<string>();

    switch (cliTool.ToLowerInvariant())
    {
      case "claude":
        var settingsPath = Path.Combine(Path.GetTempPath(), $"pb-approval-{Guid.NewGuid():N}.json");
        File.WriteAllText(settingsPath, BuildClaudeSettingsJson(workingDirectory));
        return new[] { "--settings", settingsPath };

      case "gemini":
        WriteConfigIfAbsent(
          Path.Combine(workingDirectory, ".gemini", "settings.json"),
          BuildGeminiSettingsJson(workingDirectory));
        return new[] { "--approval-mode=yolo" };

      case "copilot":
        WriteConfigIfAbsent(
          Path.Combine(workingDirectory, ".github", "copilot", "settings.json"),
          BuildCopilotSettingsJson(workingDirectory));
        return Array.Empty<string>();

      default:
        return Array.Empty<string>();
    }
  }

  /// <summary>Settings Claude: <c>hooks.PreToolUse</c> -> ma-hooks tool_approval_gate. Puro/testavel.</summary>
  public string BuildClaudeSettingsJson(string workingDirectory)
    => new JsonObject
    {
      ["hooks"] = new JsonObject
      {
        ["PreToolUse"] = new JsonArray
        {
          new JsonObject
          {
            ["matcher"] = "*",
            ["hooks"] = new JsonArray { CommandHook(workingDirectory, _options.HookTimeoutMs) }
          }
        }
      }
    }.ToJsonString();

  /// <summary>Settings Gemini: <c>hooks.BeforeTool</c> -> ma-hooks. Fail-open da CLI mitigado pelo
  /// deadline interno do adapter + fail-closed do hook. Puro/testavel.</summary>
  public string BuildGeminiSettingsJson(string workingDirectory)
    => new JsonObject
    {
      ["hooks"] = new JsonObject
      {
        ["BeforeTool"] = new JsonArray
        {
          new JsonObject
          {
            ["hooks"] = new JsonArray { CommandHook(workingDirectory, _options.HookTimeoutMs) }
          }
        }
      }
    }.ToJsonString();

  /// <summary>Settings Copilot: <c>hooks.preToolUse</c> -> ma-hooks (timeout em segundos). Puro/testavel.</summary>
  public string BuildCopilotSettingsJson(string workingDirectory)
    => new JsonObject
    {
      ["hooks"] = new JsonObject
      {
        ["preToolUse"] = new JsonArray
        {
          new JsonObject
          {
            ["type"] = "command",
            ["command"] = HookCommand(workingDirectory),
            ["timeoutSec"] = Math.Max(1, _options.HookTimeoutMs / 1000)
          }
        }
      }
    }.ToJsonString();

  private JsonObject CommandHook(string workingDirectory, int timeoutMs)
    => new()
    {
      ["type"] = "command",
      ["command"] = HookCommand(workingDirectory),
      ["timeout"] = timeoutMs
    };

  private string HookCommand(string workingDirectory)
    => $"\"{ResolveHooksExecutable(workingDirectory)}\" {GateSubcommand}";

  /// <summary>Hook Kiro V3; timeout em segundos e comando .NET explicito.</summary>
  public object[] KiroHooks(string workingDirectory)
    => !_options.InjectToolGate ? [] :
    [new { name = "portal-tool-approval", trigger = "PreToolUse", matcher = "*",
      action = new { type = "command", command = $"dotnet \"{ResolveHooksExecutable(workingDirectory)}\" {GateSubcommand}" },
      timeout = Math.Max(1, _options.HookTimeoutMs / 1000) }];

  private void WriteConfigIfAbsent(string path, string content)
  {
    if (File.Exists(path))
      return;

    var directory = Path.GetDirectoryName(path);
    if (!string.IsNullOrEmpty(directory))
      Directory.CreateDirectory(directory);

    File.WriteAllText(path, content);
  }

  private string ResolveHooksExecutable(string workingDirectory)
    => string.IsNullOrWhiteSpace(_options.HooksExecutablePath)
      ? Path.Combine(workingDirectory, ".ai", "hooks", "bin", "ma-hooks.dll")
      : _options.HooksExecutablePath!;
}
