using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// O ultimo turno da sessao chega ao Portal: o <c>usage_tracker</c> guarda no PreToolUse de onde
/// ler a sessao, e o <c>end-activity</c> le e envia o acumulado ANTES de concluir a execucao. Cobre
/// tambem o localizador do arquivo pelo id (Copilot, Codex e Gemini) e o "nao medido".
/// </summary>
[Collection(ConsoleCaptureCollection.Name)]
public sealed class HarnessUsageFlushTests : IDisposable
{
  private static readonly string[] ClaudeTranscript =
  [
    """{"type":"user","timestamp":"2026-10-27T10:00:00Z","message":{"content":"oi"}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:05Z","message":{"id":"m1","content":[{"type":"tool_use","id":"t1","name":"Bash"}],"usage":{"input_tokens":10,"output_tokens":5,"cache_read_input_tokens":100,"cache_creation_input_tokens":20}}}""",
  ];

  private readonly string _home = Path.Combine(Path.GetTempPath(), $"usage-flush-{Guid.NewGuid():N}");
  private readonly IExecutionState _state = Substitute.For<IExecutionState>();
  private readonly IStepRunReporter _reporter = Substitute.For<IStepRunReporter>();

  public HarnessUsageFlushTests()
  {
    Directory.CreateDirectory(_home);
    _state.ExecutionId.Returns("exec-1");
    _reporter.Report(Arg.Any<string>(), Arg.Any<ExternalStepRunReport>()).Returns(true);
  }

  public void Dispose()
  {
    try { Directory.Delete(_home, recursive: true); }
    catch (IOException) { }
  }

  private CliSessionLocator Locator() => new(_home, _ => null);

  private string Write(string relative, IEnumerable<string> lines)
  {
    var path = Path.Combine(_home, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllLines(path, lines);
    return path;
  }

  private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Usage", name);

  [Fact]
  public void Localizador_AchaCopilotCodexEGeminiPeloId()
  {
    var copilot = Write(Path.Combine(".copilot", "session-state", "cop-1", "events.jsonl"), ["{}"]);
    var codex = Write(Path.Combine(".codex", "sessions", "2026", "10", "19", "rollout-2026-10-19T09-37-12-cdx-123.jsonl"), ["{}"]);
    var gemini = Write(Path.Combine(".gemini", "tmp", "proj", "chats", "session-2026-10-29T10-00-1bd20f26.jsonl"),
      ["""{"sessionId":"1bd20f26-a79e-4156-a77a-a16872107269"}"""]);

    var locator = Locator();

    Assert.Equal(copilot, locator.Locate(null, "cop-1"));
    Assert.Equal(codex, locator.Locate(null, "cdx-123"));
    Assert.Equal(gemini, locator.Locate(null, "1bd20f26-a79e-4156-a77a-a16872107269"));
    Assert.Null(locator.Locate(null, "nao-existe"));
    Assert.Null(locator.Locate(null, "..\\fora"));
    Assert.Equal("dado.jsonl", locator.Locate("dado.jsonl", "cop-1"));
  }

  [Fact]
  public void Hook_CopilotSemCaminho_LeOEventsJsonlPeloId()
  {
    var events = File.ReadAllLines(Fixture("copilot-events.jsonl"));
    Write(Path.Combine(".copilot", "session-state", "cop-1", "events.jsonl"), events);
    var hook = new UsageTrackerHook(_state, _ => EHarnessMode.On, _reporter, Substitute.For<IUsageSessionRegistry>(),
      locator: Locator());

    hook.Execute(new HookPayload(HookEventName: "agentStop", SessionId: "cop-1", IsCamelCase: true));

    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.TokensUsed == 14640
      && !r.TokensNotMeasured
      && r.UsageSource == CopilotEventsUsageReader.Source
      && r.ApiDurationMs == 1716
      && r.CacheWriteTokens == 14632));
  }

  [Fact]
  public void Hook_SemArquivoDaSessao_EnviaNaoMedidoENaoZero()
  {
    var hook = new UsageTrackerHook(_state, _ => EHarnessMode.On, _reporter, Substitute.For<IUsageSessionRegistry>(),
      locator: Locator());

    hook.Execute(new HookPayload(HookEventName: "AfterAgent", SessionId: "sem-arquivo"));

    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.TokensNotMeasured && r.TokensUsed == 0 && r.InputTokens == null));
  }

  [Fact]
  public void Hook_PreToolUse_SoGuardaAOrigemSemEnviar()
  {
    var registry = new UsageSessionFile(Path.Combine(_home, "usage"));
    var hook = new UsageTrackerHook(_state, _ => EHarnessMode.On, _reporter, registry, locator: Locator());

    hook.Execute(new HookPayload(HookEventName: "PreToolUse", ToolName: "Bash", SessionId: "s-1", TranscriptPath: "t.jsonl"));

    _reporter.DidNotReceiveWithAnyArgs().Report(default!, default!);
    var source = Assert.Single(registry.SourcesOf("exec-1"));
    Assert.Equal(1, source.Ordinal);
    Assert.Equal("s-1", source.SessionId);
    Assert.Equal("t.jsonl", source.TranscriptPath);
  }

  [Fact]
  public void Plano_UsageTrackerRodaNoPreToolUseDeShell()
  {
    Assert.Contains("usage_tracker", HookEventPlan.HooksFor("PreToolUse", "Bash"));
    Assert.Contains("usage_tracker", HookEventPlan.HooksFor("BeforeTool", "run_shell_command"));
    Assert.DoesNotContain("usage_tracker", HookEventPlan.HooksFor("PreToolUse", "Read"));
  }

  [Fact]
  public void Registro_GuardaOrigemPorSessaoNaOrdemDasEtapas()
  {
    var registry = new UsageSessionFile(Path.Combine(_home, "usage"));

    registry.RememberSource("exec-1", "a", "a", "a.jsonl");
    registry.RememberSource("exec-1", "b", "b", null);
    registry.RememberSource("exec-1", "a", "a", null);

    var sources = registry.SourcesOf("exec-1");
    Assert.Equal(2, sources.Count);
    Assert.Equal(("a", 1, "a.jsonl"), (sources[0].SessionKey, sources[0].Ordinal, sources[0].TranscriptPath));
    Assert.Equal(("b", 2, (string?)null), (sources[1].SessionKey, sources[1].Ordinal, sources[1].TranscriptPath));
    Assert.Empty(registry.SourcesOf("outra"));
  }

  [Fact]
  public void Flush_EnviaOAcumuladoDeCadaSessao()
  {
    var claude = Write("claude.jsonl", ClaudeTranscript);
    var sessions = Substitute.For<IUsageSessionRegistry>();
    sessions.SourcesOf("exec-1").Returns(
    [
      new UsageSessionSource("s1", 1, "s1", claude),
      new UsageSessionSource("s2", 2, "sem-arquivo", null),
    ]);
    var flusher = new HarnessUsageFlusher(_state, _reporter, sessions, new HarnessUsageReports(Locator()));

    var result = flusher.Flush("exec-1");

    Assert.Equal(new UsageFlushResult(2, 2, 135, 1), result);
    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.StepOrder == 1 && r.TokensUsed == 135 && r.UsageSource == TranscriptUsageReader.ClaudeSource));
    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.StepOrder == 2 && r.TokensNotMeasured));
  }

  [Fact]
  public void EndActivity_EnviaOConsumoAntesDeConcluir()
  {
    var order = new List<string>();
    var api = Substitute.For<IApiClient>();
    api.Send(default!, default!, default, default, default).ReturnsForAnyArgs(call =>
    {
      order.Add($"{call.ArgAt<string>(0)} {call.ArgAt<string>(1)}");
      return new ApiResponse(200, "{}");
    });
    var usage = Substitute.For<IUsageFlusher>();
    usage.Flush("exec-9").Returns(_ =>
    {
      order.Add("flush");
      return new UsageFlushResult(1, 1, 135, 0);
    });

    var mirror = new InMemoryMirror();
    mirror.Save("ISS-1", new JsonObject { ["issue"] = "ISS-1", ["execution_id"] = "exec-9", ["started_at"] = "2026-07-11T08:00:00+00:00" });
    var tool = new TrackActivityTool(api, mirror, new FixedClock(), new InMemoryActiveExecution(), usage: usage);

    var output = new StringWriter();
    var original = Console.Out;
    Console.SetOut(output);
    int exit;
    try { exit = tool.Run(["end-activity", "--issue", "ISS-1", "--status", "completed", "--final-verdict", "ok"]); }
    finally { Console.SetOut(original); }

    Assert.Equal(0, exit);
    Assert.Equal(["flush", "PUT /api/executions/exec-9/complete"], order);
    Assert.Contains("consumo enviado", output.ToString());
  }

  private sealed class FixedClock : IClock
  {
    public DateTimeOffset UtcNow { get; } = new(2026, 7, 11, 9, 0, 0, TimeSpan.Zero);
    public void Sleep(TimeSpan duration) { }
  }
}
