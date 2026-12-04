using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Harness;

/// <summary>
/// "Deseja utilizar o harness?" e a primeira coisa do contexto da sessao, com o id da sessao ja
/// nos dois comandos. So o hook recebe esse id: se a pergunta saisse sem ele, o modelo gravaria a
/// resposta na chave errada e os hooks nao a leriam.
/// </summary>
public class SessionContextHarnessQuestionTests
{
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();
  private readonly HarnessModeResolverTests.FakeHarnessModeStore _store = new();

  public SessionContextHarnessQuestionTests()
  {
    _api.GetSessionContext().Returns(SessionContextResult.Failed(ESessionContextFailure.ApiUnreachable));
  }

  private string Context(Func<string, string?> environment, string? sessionId = "sessao-a")
  {
    var hook = new SessionContextHook(_api, _templates, harness: new HarnessModeResolver(_store, environment));
    return hook.Execute(new HookPayload(SessionId: sessionId, HookEventName: "SessionStart")).Message!;
  }

  [Fact]
  public void SemResposta_SoPerguntaComOIdDaSessaoNosDoisComandosESemChamarAApi()
  {
    var text = Context(_ => null);

    Assert.StartsWith("PRIMEIRA PERGUNTA DA SESSAO", text);
    Assert.Contains("Deseja utilizar o harness?", text);
    Assert.Contains("harness on --session sessao-a", text);
    Assert.Contains("harness off --session sessao-a", text);
    Assert.DoesNotContain("CONTEXTO DA SESSAO", text);
    _api.DidNotReceive().GetSessionContext();
    Assert.True(
      text.IndexOf("start-workflow-ai.exe", StringComparison.Ordinal)
        < text.IndexOf("harness on --session", StringComparison.Ordinal),
      "No Sim, o start-workflow-ai.exe precisa vir antes do harness on.");
  }

  [Fact]
  public void IdDaSessao_SaiNormalizadoComoOComandoGrava()
  {
    var text = Context(_ => null, sessionId: "abc/../def");

    Assert.Contains("--session " + HarnessSessionKey.Of("abc/../def"), text);
    Assert.DoesNotContain("abc/../def", text);
  }

  [Fact]
  public void Ligado_ContextoSemPergunta()
  {
    _store.Mode = EHarnessMode.On;

    var text = Context(_ => null);

    Assert.DoesNotContain("Deseja utilizar o harness?", text);
    Assert.Contains("CONTEXTO DA SESSAO", text);
  }

  /// <summary>Sessao desligada nao chama a API (ela nem esta no ar) e recebe o aviso em todo
  /// SessionStart, inclusive na retomada e na compactacao.</summary>
  [Fact]
  public void Desligado_SoOAvisoESemChamarAApi()
  {
    _store.Mode = EHarnessMode.Off;

    var text = Context(_ => null);

    Assert.StartsWith("HARNESS DESLIGADO NESTA SESSAO", text);
    Assert.Contains("nenhum hook roda", text);
    Assert.Contains("Nao peca ISSUE", text);
    Assert.Contains("harness on --session sessao-a", text);
    Assert.DoesNotContain("CONTEXTO DA SESSAO", text);
    Assert.DoesNotContain("PRIMEIRA PERGUNTA DA SESSAO", text);
    _api.DidNotReceive().GetSessionContext();
  }

  [Fact]
  public void SessaoDoPortal_IgnoraRespostaDesligadaGravada()
  {
    _store.Mode = EHarnessMode.Off;

    var text = Context(name => name == "PEOPLEBUDGET_TOKEN" ? "token" : null);

    Assert.Contains("CONTEXTO DA SESSAO", text);
    Assert.DoesNotContain("HARNESS DESLIGADO", text);
  }

  [Fact]
  public void SessaoDoPortal_NaoPergunta()
  {
    var text = Context(name => name == "PEOPLEBUDGET_ACTIVE_AGENT" ? "backend-developer" : null);

    Assert.DoesNotContain("Deseja utilizar o harness?", text);
  }

  [Fact]
  public void SemResolvedor_ContextoComoAntes()
  {
    var hook = new SessionContextHook(_api, _templates);

    var text = hook.Execute(new HookPayload(SessionId: "sessao-a", HookEventName: "SessionStart")).Message!;

    Assert.DoesNotContain("Deseja utilizar o harness?", text);
  }
}
