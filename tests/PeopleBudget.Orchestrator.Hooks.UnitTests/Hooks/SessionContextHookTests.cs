using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

public class SessionContextHookTests
{
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();

  private SessionContextHook Hook() => new(_api, _templates);

  private static HookPayload SessionStart() => new(HookEventName: "SessionStart");

  private static SessionContext Full() => new(
    UserId: "be577142-d017-46d6-9cff-8ded1411d998",
    Email: "pessoa@totvs.com.br",
    DisplayName: "Pessoa Exemplo",
    Squads: ["Squad Alpha"],
    Projects:
    [
      new SessionProject("p1", "HR-PEOPLEBUDGET", "hr-peoplebudget", "Desenvolvedor", true),
      new SessionProject("p2", "AppMeuRH", "appmeurh", "Membro", false),
    ],
    ActiveProject: new SessionProject("p1", "HR-PEOPLEBUDGET", "hr-peoplebudget", "Desenvolvedor", true),
    SubProjects:
    [
      new SessionSubProject("s1", "AI", "ai", true, @"C:\Projetos\hr-workflow-ai", true),
      new SessionSubProject("s2", "FrontEnd", "frontend", false, null, false),
    ],
    Workflows:
    [
      new SessionWorkflow("basic", "Workflow Basic", "Fluxo padrao da ISSUE", true),
      new SessionWorkflow("middle", "Workflow Middle", null, false),
    ]);

  [Fact]
  public void InjectsContextOnSessionStart()
  {
    _api.GetSessionContext().Returns(SessionContextResult.Ok(Full()));

    var decision = Hook().Execute(SessionStart());

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Equal("SessionStart", decision.EventName);
  }

  [Fact]
  public void ListsProjectsAndMarksTheActiveOne()
  {
    var text = SessionContextHook.Format(SessionContextResult.Ok(Full()));

    Assert.Contains("HR-PEOPLEBUDGET", text);
    Assert.Contains("AppMeuRH", text);
    Assert.Contains("ATIVO NESTA SESSAO", text);
  }

  [Fact]
  public void ShowsSubProjectPathAndFlagsTheMissingOne()
  {
    var text = SessionContextHook.Format(SessionContextResult.Ok(Full()));

    Assert.Contains(@"C:\Projetos\hr-workflow-ai", text);
    Assert.Contains("hub .ai/ e data/", text);
    Assert.Contains("caminho nao cadastrado nesta maquina", text);
  }

  [Fact]
  public void ListsWorkflowsWithTitleAndUseWhen()
  {
    var text = SessionContextHook.Format(SessionContextResult.Ok(Full()));

    Assert.Contains("basic: Workflow Basic", text);
    Assert.Contains("quando usar: Fluxo padrao da ISSUE", text);
    Assert.Contains("[compartilhado]", text);
  }

  /// <summary>A regra que da razao de existir ao <see cref="SessionContextResult"/>:
  /// falha de infraestrutura nao pode virar "voce nao tem projeto nenhum".</summary>
  [Theory]
  [InlineData(ESessionContextFailure.MissingToken, "Token do harness")]
  [InlineData(ESessionContextFailure.ApiUnreachable, "nao respondeu")]
  [InlineData(ESessionContextFailure.Unauthorized, "401/403")]
  [InlineData(ESessionContextFailure.ApiError, "log da API")]
  [InlineData(ESessionContextFailure.InvalidPayload, "formato inesperado")]
  public void FailureReportsReasonAndForbidsInvention(ESessionContextFailure failure, string expected)
  {
    var text = SessionContextHook.Format(SessionContextResult.Failed(failure));

    Assert.Contains(expected, text);
    Assert.Contains("NAO invente projeto", text);
    Assert.DoesNotContain("Projetos:", text);
  }

  [Fact]
  public void FailureStillInjectsContextInsteadOfSilence()
  {
    _api.GetSessionContext().Returns(SessionContextResult.Failed(ESessionContextFailure.MissingToken));

    var decision = Hook().Execute(SessionStart());

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains("contexto indisponivel", decision.Message);
  }

  [Fact]
  public void SessionWithoutActiveProjectTellsTheAgentToAsk()
  {
    var context = Full() with { ActiveProject = null, SubProjects = [], Workflows = [] };

    var text = SessionContextHook.Format(SessionContextResult.Ok(context));

    Assert.Contains("PERGUNTE antes de agir", text);
    Assert.Contains("nenhum workflow no catalogo", text);
  }

  [Fact]
  public void UserWithoutProjectsIsReportedAsAccessProblem()
  {
    var context = Full() with { Projects = [], ActiveProject = null };

    var text = SessionContextHook.Format(SessionContextResult.Ok(context));

    Assert.Contains("nenhum projeto vinculado", text);
  }
}
