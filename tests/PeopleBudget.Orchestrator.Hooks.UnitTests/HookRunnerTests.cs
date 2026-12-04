using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

// RIC-51/HOOKS-2: runner transversal com telemetria. Mapeia HookDecision -> status
// (ok|warn|block), mede duracao e NUNCA propaga excecao (hook que quebra vira Allow).
public class HookRunnerTests
{
  private sealed class CapturingSink : ITelemetrySink
  {
    public int Calls;
    public string? HookName;
    public string? Status;
    public string? Output;
    public string? Error;
    public string? SessionId;

    public void Record(string hookName, string status, string? output, string? error,
      DateTimeOffset startedAt, string? sessionId = null)
    {
      Calls++;
      HookName = hookName;
      Status = status;
      Output = output;
      Error = error;
      SessionId = sessionId;
    }
  }

  private sealed class FakeHook(string name, Func<HookPayload, HookDecision> body) : IHook
  {
    public string Name => name;
    public HookDecision Execute(HookPayload payload) => body(payload);
  }

  private static readonly HookPayload Payload = new(SessionId: "sess-1");

  [Fact]
  public void Run_Block_MapsToBlock_AndForwardsMessage()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    var result = runner.Run(new FakeHook("file_scope_guard", _ => HookDecision.Block("fora de escopo")), Payload);

    Assert.Equal(EHookAction.Block, result.Action);
    Assert.Equal("block", sink.Status);
    Assert.Equal("file_scope_guard", sink.HookName);
    Assert.Equal("fora de escopo", sink.Output);
    Assert.Equal("sess-1", sink.SessionId);
    Assert.Equal(1, sink.Calls);
  }

  [Fact]
  public void Run_Warn_MapsToWarn()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    runner.Run(new FakeHook("ascii_markdown_guard", _ => HookDecision.Warn("diacriticos")), Payload);

    Assert.Equal("warn", sink.Status);
  }

  [Fact]
  public void Run_AllowWithMessage_MapsToWarn()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    runner.Run(new FakeHook("h", _ => new HookDecision(EHookAction.Allow, "aviso")), Payload);

    Assert.Equal("warn", sink.Status);
  }

  [Fact]
  public void Run_Allow_MapsToOk_AndNoOutput()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    runner.Run(new FakeHook("h", _ => HookDecision.Allow()), Payload);

    Assert.Equal("ok", sink.Status);
    Assert.Null(sink.Output);
  }

  [Fact]
  public void Run_Context_MapsToOk_AndDoesNotLeakOutput()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    runner.Run(new FakeHook("h", _ => HookDecision.Context("contexto para o turno")), Payload);

    // Context vai para o stdout (nao e aviso): status ok e sem output de telemetria.
    Assert.Equal("ok", sink.Status);
    Assert.Null(sink.Output);
  }

  [Fact]
  public void Run_HookThrows_ReturnsAllow_AndRecordsWarnWithError()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    var result = runner.Run(
      new FakeHook("boom", _ => throw new InvalidOperationException("kaboom")), Payload);

    Assert.Equal(EHookAction.Allow, result.Action); // hook que quebra NUNCA bloqueia
    Assert.Equal("warn", sink.Status);
    Assert.NotNull(sink.Error);
    Assert.Contains("hook crashed", sink.Error);
    Assert.Contains("kaboom", sink.Error);
  }

  [Fact]
  public void Run_AlwaysRecordsExactlyOnce()
  {
    var sink = new CapturingSink();
    var runner = new HookRunner(sink);

    runner.Run(new FakeHook("h", _ => HookDecision.Allow()), Payload);

    Assert.Equal(1, sink.Calls);
  }
}
