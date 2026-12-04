using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// Teto de chamadas de modelo no BeforeModel do Gemini (RIC-271, item 2.3): barra antes de
/// gastar, e o prompt seguinte comeca do zero.
/// </summary>
public sealed class ModelCallBudgetHookTests : IDisposable
{
  private readonly string _home = Path.Combine(Path.GetTempPath(), "pb-model-calls-" + Guid.NewGuid().ToString("N"));

  public void Dispose()
  {
    if (Directory.Exists(_home)) Directory.Delete(_home, recursive: true);
  }

  private ModelCallBudgetHook Hook(string? limit = "3")
    => new(new ModelCallCounterFile(_home), new RepositoryMessageTemplates(), name => name == ModelCallBudgetRule.LimitVariable ? limit : null);

  private static HookPayload BeforeModel(string session = "s1") => new(SessionId: session, HookEventName: "BeforeModel");

  private static HookPayload NewPrompt(string eventName, string session = "s1") => new(SessionId: session, HookEventName: eventName);

  [Fact]
  public void AteOTeto_Passa_EAcimaDele_Bloqueia()
  {
    var hook = Hook();

    Assert.Equal(EHookAction.Allow, hook.Execute(BeforeModel()).Action);
    Assert.Equal(EHookAction.Allow, hook.Execute(BeforeModel()).Action);
    Assert.Equal(EHookAction.Allow, hook.Execute(BeforeModel()).Action);
    var blocked = hook.Execute(BeforeModel());

    Assert.Equal(EHookAction.Block, blocked.Action);
    Assert.Contains("Chamada de modelo 4 recusada", blocked.Message);
    Assert.Contains("teto e 3 por prompt", blocked.Message);
  }

  [Theory]
  [InlineData("BeforeAgent")]
  [InlineData("UserPromptSubmit")]
  public void NovoPrompt_ZeraAContagem(string eventName)
  {
    var hook = Hook(limit: "1");
    hook.Execute(BeforeModel());
    Assert.Equal(EHookAction.Block, hook.Execute(BeforeModel()).Action);

    Assert.Equal(EHookAction.Allow, hook.Execute(NewPrompt(eventName)).Action);

    Assert.Equal(EHookAction.Allow, hook.Execute(BeforeModel()).Action);
  }

  [Fact]
  public void SessoesDiferentes_ContamSeparado()
  {
    var hook = Hook(limit: "1");
    hook.Execute(BeforeModel("a"));

    Assert.Equal(EHookAction.Allow, hook.Execute(BeforeModel("b")).Action);
    Assert.Equal(EHookAction.Block, hook.Execute(BeforeModel("a")).Action);
  }

  [Fact]
  public void SemSessao_NaoBloqueia()
    => Assert.Equal(EHookAction.Allow, Hook(limit: "1").Execute(new HookPayload(HookEventName: "BeforeModel")).Action);

  [Theory]
  [InlineData(null, 60)]
  [InlineData("", 60)]
  [InlineData("abc", 60)]
  [InlineData("0", 60)]
  [InlineData("-5", 60)]
  [InlineData("120", 120)]
  public void Teto_VemDaVariavel_OuDoPadrao(string? raw, int expected)
    => Assert.Equal(expected, ModelCallBudgetRule.ResolveLimit(raw));

  [Fact]
  public void SessionIdComCaracterInvalido_NaoQuebraOContador()
  {
    var counter = new ModelCallCounterFile(_home);

    Assert.Equal(1, counter.Increment("../../etc:passwd"));
    Assert.Equal(2, counter.Increment("../../etc:passwd"));
    Assert.Single(Directory.GetFiles(Path.Combine(_home, "model-calls")));
  }

  [Fact]
  public void PlanoDeEventos_LigaOHookNoBeforeModelENoNovoPrompt()
  {
    Assert.Contains("model_call_budget", HookEventPlan.HooksFor("BeforeModel", null));
    Assert.Contains("model_call_budget", HookEventPlan.HooksFor("BeforeAgent", null));
    Assert.Contains("model_call_budget", HookEventPlan.HooksFor("UserPromptSubmit", null));
  }
}
