using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Harness;

public class KiroSessionStartTests
{
  [Fact]
  public void NativeEvent_AsksWithItsRealId_WithoutCallingApi()
  {
    var api = Substitute.For<IOrchestratorApi>();
    var store = new HarnessModeResolverTests.FakeHarnessModeStore();
    var hook = new SessionContextHook(api, new RepositoryMessageTemplates(),
      harness: new HarnessModeResolver(store, _ => null));
    var payload = HookProtocol.ParsePayload("""{"hook_event_name":"SessionStart","session_id":"sess_kiro-808","cwd":"C:/workspace"}""");
    using var output = new StringWriter();
    using var error = new StringWriter();

    Assert.Equal(0, KiroSessionStartCommand.Run(payload, () => hook, false, output, error));

    Assert.StartsWith("PRIMEIRA PERGUNTA DA SESSAO", output.ToString());
    Assert.Contains("harness on --session sess_kiro-808", output.ToString());
    Assert.Contains("harness off --session sess_kiro-808", output.ToString());
    Assert.DoesNotContain("hookSpecificOutput", output.ToString());
    Assert.Equal(string.Empty, error.ToString());
    api.DidNotReceive().GetSessionContext();
  }

  [Theory]
  [InlineData("{}")]
  [InlineData("{\"session_id\":\" \"}")]
  [InlineData("invalid")]
  public void MissingIdentity_NeverCreatesFallbackOrExecutesContext(string raw)
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(1, KiroSessionStartCommand.Run(HookProtocol.ParsePayload(raw),
      () => throw new InvalidOperationException("Context must not run"), false, output, error));
    Assert.Equal(string.Empty, output.ToString());
    Assert.Contains("sem session_id", error.ToString());
  }

  [Fact]
  public void Off_ResumedSessionKeepsDecision_WithoutCallingApi()
  {
    var api = Substitute.For<IOrchestratorApi>();
    var store = new HarnessModeResolverTests.FakeHarnessModeStore { Mode = EHarnessMode.Off };
    var hook = new SessionContextHook(api, new RepositoryMessageTemplates(),
      harness: new HarnessModeResolver(store, _ => null));
    using var output = new StringWriter();
    using var error = new StringWriter();

    KiroSessionStartCommand.Run(new HookPayload(SessionId: "kiro-resumed"), () => hook, false, output, error);

    Assert.StartsWith("HARNESS DESLIGADO NESTA SESSAO", output.ToString());
    Assert.DoesNotContain("PRIMEIRA PERGUNTA", output.ToString());
    api.DidNotReceive().GetSessionContext();
  }

  [Fact]
  public void On_ResumedSessionLoadsContextWithExistingIdentity()
  {
    var api = Substitute.For<IOrchestratorApi>();
    api.GetSessionContext().Returns(SessionContextResult.Failed(ESessionContextFailure.ApiUnreachable));
    var store = new HarnessModeResolverTests.FakeHarnessModeStore { Mode = EHarnessMode.On };
    var hook = new SessionContextHook(api, new RepositoryMessageTemplates(),
      harness: new HarnessModeResolver(store, _ => null));
    using var output = new StringWriter();
    using var error = new StringWriter();

    KiroSessionStartCommand.Run(new HookPayload(SessionId: "kiro-resumed"), () => hook, false, output, error);

    Assert.Contains("CONTEXTO DA SESSAO", output.ToString());
    Assert.DoesNotContain("PRIMEIRA PERGUNTA", output.ToString());
    api.Received(1).GetSessionContext();
  }

  [Fact]
  public void DirectContextWithoutPayload_DoesNotCallApiOrInventQuestionId()
  {
    var api = Substitute.For<IOrchestratorApi>();
    var store = new HarnessModeResolverTests.FakeHarnessModeStore();
    var hook = new SessionContextHook(api, new RepositoryMessageTemplates(),
      harness: new HarnessModeResolver(store, _ => null));
    var decision = hook.Execute(new HookPayload());
    Assert.Contains("nao recebeu o ID original", decision.Message);
    Assert.DoesNotContain("--session default", decision.Message);
    api.DidNotReceive().GetSessionContext();
  }

  [Fact]
  public void PortalSession_DoesNotRunInteractiveBootstrap()
  {
    using var output = new StringWriter();
    using var error = new StringWriter();
    Assert.Equal(0, KiroSessionStartCommand.Run(new HookPayload(SessionId: "portal-session"),
      () => throw new InvalidOperationException("Portal already supplies its context"), true, output, error));
    Assert.Equal(string.Empty, output.ToString());
    Assert.Equal(string.Empty, error.ToString());
  }
}
