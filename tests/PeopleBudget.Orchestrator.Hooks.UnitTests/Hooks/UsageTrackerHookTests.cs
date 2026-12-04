using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// O <c>usage_tracker</c> leva ao Portal os tokens e as ferramentas da sessao do harness. So
/// envia com o harness ligado e uma execucao ativa, e nunca bloqueia a sessao.
/// </summary>
public sealed class UsageTrackerHookTests : IDisposable
{
  private static readonly string[] MainTranscript =
  [
    """{"type":"user","timestamp":"2026-10-27T10:00:00Z","message":{"content":"oi"}}""",
    """{"type":"assistant","timestamp":"2026-10-27T10:00:05Z","message":{"id":"m1","content":[{"type":"tool_use","id":"t1","name":"Read"}],"usage":{"input_tokens":10,"output_tokens":5,"cache_read_input_tokens":100,"cache_creation_input_tokens":20}}}""",
    """{"type":"assistant","isSidechain":true,"timestamp":"2026-10-27T10:01:00Z","message":{"id":"side","usage":{"input_tokens":999}}}""",
  ];

  private static readonly string[] AgentTranscript =
  [
    """{"type":"assistant","isSidechain":true,"timestamp":"2026-10-27T10:01:00Z","message":{"id":"s1","content":[{"type":"tool_use","id":"g1","name":"Grep"}],"usage":{"input_tokens":7,"output_tokens":3}}}""",
  ];

  private readonly IExecutionState _state = Substitute.For<IExecutionState>();
  private readonly IStepRunReporter _reporter = Substitute.For<IStepRunReporter>();
  private readonly IUsageSessionRegistry _sessions = Substitute.For<IUsageSessionRegistry>();
  private readonly string _dir = Path.Combine(Path.GetTempPath(), $"usage-hook-{Guid.NewGuid():N}");
  private EHarnessMode _mode = EHarnessMode.On;

  public UsageTrackerHookTests()
  {
    Directory.CreateDirectory(_dir);
    _state.ExecutionId.Returns("exec-1");
    _sessions.OrdinalOf(Arg.Any<string>(), Arg.Any<string>()).Returns(1);
    _reporter.Report(Arg.Any<string>(), Arg.Any<ExternalStepRunReport>()).Returns(true);
  }

  public void Dispose()
  {
    try { Directory.Delete(_dir, recursive: true); }
    catch (IOException) { }
  }

  private UsageTrackerHook Hook()
    => new(_state, _ => _mode, _reporter, _sessions, () => DateTimeOffset.Parse("2026-10-27T12:00:00Z"),
      new PeopleBudget.Orchestrator.Hooks.Application.Services.CliSessionLocator(_dir, _ => null));

  private string WriteTranscript(string name, string[] lines)
  {
    var path = Path.Combine(_dir, name);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllLines(path, lines);
    return path;
  }

  [Fact]
  public void HarnessDesligado_NaoEnvia()
  {
    _mode = EHarnessMode.Off;
    var transcript = WriteTranscript("s.jsonl", MainTranscript);

    var decision = Hook().Execute(new HookPayload(HookEventName: "Stop", SessionId: "s", TranscriptPath: transcript));

    Assert.Equal(EHookAction.Allow, decision.Action);
    _reporter.DidNotReceiveWithAnyArgs().Report(default!, default!);
  }

  [Fact]
  public void HarnessDesligado_PoliticaNemDespachaOHook()
  {
    var planned = HookEventPlan.HooksFor("Stop", null);

    Assert.Contains("usage_tracker", planned);
    Assert.DoesNotContain("usage_tracker", HarnessHookPolicy.Filter(planned, EHarnessMode.Off));
    Assert.Contains("usage_tracker", HarnessHookPolicy.Filter(planned, EHarnessMode.On));
  }

  [Fact]
  public void SemExecucaoAtiva_NaoEnvia()
  {
    _state.ExecutionId.Returns((string?)null);
    var transcript = WriteTranscript("s.jsonl", MainTranscript);

    var decision = Hook().Execute(new HookPayload(HookEventName: "Stop", SessionId: "s", TranscriptPath: transcript));

    Assert.Equal(EHookAction.Allow, decision.Action);
    _reporter.DidNotReceiveWithAnyArgs().Report(default!, default!);
  }

  [Theory]
  [InlineData("Stop")]
  [InlineData("SessionEnd")]
  public void SessaoPrincipal_EnviaOAcumuladoSemOsSubagentes(string evento)
  {
    var transcript = WriteTranscript("s.jsonl", MainTranscript);

    Hook().Execute(new HookPayload(HookEventName: evento, SessionId: "s", TranscriptPath: transcript));

    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.AgentName == UsageTrackerHook.MainAgentName
      && r.StepOrder == 1
      && r.TurnIndex == null
      && r.TokensUsed == 135
      && r.Turns == 1
      && r.OutputSummary == "Read x1"
      && !r.TokensNotMeasured
      && r.UsageSource == "claude-transcript"
      && r.InputTokens == 10 && r.OutputTokens == 5 && r.CacheReadTokens == 100 && r.CacheWriteTokens == 20
      && r.StartedAt == DateTimeOffset.Parse("2026-10-27T10:00:00Z")));
  }

  [Fact]
  public void SessaoPrincipal_UsaOAgenteAtivoEAOrdemDaSessao()
  {
    _state.ActiveAgent.Returns("Backend");
    _sessions.OrdinalOf("exec-1", "s2").Returns(2);
    var transcript = WriteTranscript("s2.jsonl", MainTranscript);

    Hook().Execute(new HookPayload(HookEventName: "Stop", SessionId: "s2", TranscriptPath: transcript));

    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.AgentName == "Backend" && r.StepOrder == 2));
  }

  [Fact]
  public void Subagente_UmaEtapaPropriaComOTranscriptDele()
  {
    var main = WriteTranscript("s.jsonl", MainTranscript);
    var agent = WriteTranscript(Path.Combine("s", "subagents", "agent-a1.jsonl"), AgentTranscript);

    Hook().Execute(new HookPayload(
      HookEventName: "SubagentStop", SessionId: "s", TranscriptPath: main,
      AgentTranscriptPath: agent, AgentId: "a1", AgentType: "Explore"));

    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.AgentName == "Explore"
      && r.StepOrder == 1
      && r.TurnIndex == 1
      && r.TokensUsed == 10
      && r.OutputSummary == "Grep x1"));
  }

  [Fact]
  public void SubagenteSemTranscriptProprio_NaoEnvia()
  {
    Hook().Execute(new HookPayload(HookEventName: "SubagentStop", SessionId: "s", AgentType: "Explore"));

    _reporter.DidNotReceiveWithAnyArgs().Report(default!, default!);
  }

  [Fact]
  public void CliSemArquivoDaSessao_EnviaAEtapaComoNaoMedida()
  {
    Hook().Execute(new HookPayload(HookEventName: "agentStop", SessionId: "s", IsCamelCase: true));

    _reporter.Received(1).Report("exec-1", Arg.Is<ExternalStepRunReport>(r =>
      r.TokensNotMeasured
      && r.TokensUsed == 0
      && r.Turns == null
      && r.StartedAt == null
      && r.OutputSummary == UsageTrackerHook.NoTranscriptSummary));
  }

  [Fact]
  public void TranscriptInformadoMasInexistente_NaoZeraOAcumulado()
  {
    Hook().Execute(new HookPayload(
      HookEventName: "Stop", SessionId: "s", TranscriptPath: Path.Combine(_dir, "sumiu.jsonl")));

    _reporter.DidNotReceiveWithAnyArgs().Report(default!, default!);
  }

  [Fact]
  public void FalhaDeEnvio_AvisaSemBloquear()
  {
    _reporter.Report(Arg.Any<string>(), Arg.Any<ExternalStepRunReport>()).Returns(false);
    var transcript = WriteTranscript("s.jsonl", MainTranscript);

    var decision = Hook().Execute(new HookPayload(HookEventName: "Stop", SessionId: "s", TranscriptPath: transcript));

    Assert.Equal(EHookAction.Allow, decision.Action);
    Assert.False(string.IsNullOrWhiteSpace(decision.Message));
  }

  [Fact]
  public void OutroEvento_NaoEnvia()
  {
    var transcript = WriteTranscript("s.jsonl", MainTranscript);

    Hook().Execute(new HookPayload(HookEventName: "PreToolUse", SessionId: "s", TranscriptPath: transcript));

    _reporter.DidNotReceiveWithAnyArgs().Report(default!, default!);
  }

  [Fact]
  public void NumeracaoDasSessoes_EstavelPorExecucao()
  {
    var registry = new UsageSessionFile(Path.Combine(_dir, "usage"));

    Assert.Equal(1, registry.OrdinalOf("exec-1", "sessao-a"));
    Assert.Equal(2, registry.OrdinalOf("exec-1", "sessao-b"));
    Assert.Equal(1, registry.OrdinalOf("exec-1", "sessao-a"));
    Assert.Equal(1, registry.OrdinalOf("exec-2", "sessao-b"));
  }
}
