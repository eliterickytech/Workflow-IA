using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// Na sessao do harness a atividade e conduzida aqui, sem escolher workflow: o gate pede a ISSUE,
/// manda assumi-la com o <c>start-harness</c>, analisar e perguntar o proximo passo. Sem atividade
/// assumida, a primeira acao que muda alguma coisa e bloqueada.
/// </summary>
public class WorkflowTriggerGateHookTests
{
  private readonly IExecutionState _state = Substitute.For<IExecutionState>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();

  public WorkflowTriggerGateHookTests()
  {
    _state.HasActiveExecution.Returns(false);
  }

  private WorkflowTriggerGateHook Hook(string? adHoc = null)
    => new(_state, _templates, readEnvironment: _ => adHoc);

  private static HookPayload Prompt(string text)
    => new(HookEventName: "UserPromptSubmit", Prompt: text);

  [Fact]
  public void TriggerPhrase_InjectsContext()
  {
    var decision = Hook().Execute(Prompt("Vamos INICIAR ATIVIDADE COM WORKFLOW agora"));

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains("ATIVIDADE NA SESSAO DO HARNESS", decision.Message);
  }

  /// <summary>O fluxo pedido: ISSUE, cadastro com o workflow Harness, analise e o proximo passo
  /// decidido pelo operador. Nao ha workflow para escolher.</summary>
  [Fact]
  public void IssueKey_InjectsTheHarnessFlowWithoutWorkflowChoice()
  {
    var decision = Hook().Execute(Prompt("vamos desenvolver a atividade DRHOPERACAO-558"));

    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains("NAO se escolhe workflow", decision.Message);
    Assert.Contains("track_activity start-harness --issue <ISSUE>", decision.Message);
    Assert.Contains("jira_download_attachments", decision.Message);
    Assert.Contains("proximo passo", decision.Message);
    Assert.DoesNotContain("Qual WORKFLOW", decision.Message);
    Assert.Equal("UserPromptSubmit", decision.EventName);
  }

  [Fact]
  public void ActivityIntent_WithoutIssueKey_InjectsContext()
  {
    var decision = Hook().Execute(Prompt("quero iniciar uma atividade nova"));

    Assert.Equal(EHookAction.Context, decision.Action);
  }

  [Fact]
  public void UnrelatedPrompt_Allows()
  {
    var decision = Hook().Execute(Prompt("como funciona o sino de notificacoes?"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void TechnicalToken_DoesNotMatchIssueKey()
  {
    var decision = Hook().Execute(Prompt("grave o arquivo em utf-8 e calcule o hash sha-256"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void ActiveExecution_Allows()
  {
    _state.HasActiveExecution.Returns(true);

    var decision = Hook().Execute(Prompt("vamos desenvolver a atividade DRHOPERACAO-558"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void EmptyPrompt_Allows()
  {
    var decision = Hook().Execute(new HookPayload(HookEventName: "UserPromptSubmit"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  private static HookPayload Tool(string name, string? file = null, string? command = null)
    => new(HookEventName: "PreToolUse", ToolName: name, FilePath: file, Command: command);

  /// <summary>
  /// A razao de existir do braco PreToolUse: UserPromptSubmit so existe no Claude, entao
  /// nas outras tres CLIs o gate nunca dispararia. Aqui ele BLOQUEIA em vez de sugerir, e diz
  /// como assumir a ISSUE.
  /// </summary>
  [Fact]
  public void PreToolUse_EscritaSemExecucao_BloqueiaEnsinandoOStartHarness()
  {
    var decision = Hook().Execute(Tool("Write", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("src/App.tsx", decision.Message);
    Assert.Contains("track_activity start-harness --issue <ISSUE>", decision.Message);
  }

  [Fact]
  public void PreToolUse_GitMutanteSemExecucao_Bloqueia()
  {
    var decision = Hook().Execute(Tool("Bash", command: "git commit -n -m \"fix\""));

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("commit", decision.Message);
  }

  [Fact]
  public void PreToolUse_ComExecucaoAtiva_Libera()
  {
    _state.HasActiveExecution.Returns(true);

    var decision = Hook().Execute(Tool("Write", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void PreToolUse_Leitura_Libera()
  {
    var decision = Hook().Execute(Tool("Read", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void PreToolUse_SessaoAdHoc_Libera()
  {
    var decision = Hook(adHoc: "1").Execute(Tool("Write", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }
}
