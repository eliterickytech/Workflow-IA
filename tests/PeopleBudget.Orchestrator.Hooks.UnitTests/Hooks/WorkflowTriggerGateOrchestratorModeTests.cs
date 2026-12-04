using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// Modo <c>Workflow</c> (manutencao do proprio orquestrador): o AGENTS.md secao 5.0 manda
/// ignorar o gate, e ate a RIC-254 o hook bloqueava assim mesmo — travando por completo o
/// trabalho de corrigir a propria plataforma.
/// </summary>
public class WorkflowTriggerGateOrchestratorModeTests
{
  private readonly IExecutionState _state = Substitute.For<IExecutionState>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();
  private readonly IWorkspace _workspace = Substitute.For<IWorkspace>();

  public WorkflowTriggerGateOrchestratorModeTests()
  {
    _state.HasActiveExecution.Returns(false);
  }

  private WorkflowTriggerGateHook Hook() => new(_state, _templates, _workspace, _ => null);

  private static HookPayload Tool(string name, string? file = null, string? command = null)
    => new(HookEventName: "PreToolUse", ToolName: name, FilePath: file, Command: command);

  [Fact]
  public void ProjetoDoOrquestrador_LiberaEscrita()
  {
    _workspace.Slug.Returns("workflowai");

    var decision = Hook().Execute(Tool("Write", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void ProjetoDoOrquestrador_LiberaRelatorioEmDataOut()
  {
    _workspace.Slug.Returns("workflowai");

    var decision = Hook().Execute(Tool("Write", file: "data/workflowai/out/RIC-254/relatorio.md"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void ProjetoDoOrquestrador_LiberaMutacaoGit()
  {
    _workspace.Slug.Returns("workflowai");

    var decision = Hook().Execute(Tool("Bash", command: "git commit -m x"));

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  [Fact]
  public void ProjetoDeProduto_ContinuaBloqueando()
  {
    _workspace.Slug.Returns("hr-peoplebudget");

    var decision = Hook().Execute(Tool("Write", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Block, decision.Action);
  }

  [Fact]
  public void SemWorkspace_ContinuaBloqueando()
  {
    var hook = new WorkflowTriggerGateHook(_state, _templates, readEnvironment: _ => null);

    var decision = hook.Execute(Tool("Write", file: "src/App.tsx"));

    Assert.Equal(EHookAction.Block, decision.Action);
  }
}
