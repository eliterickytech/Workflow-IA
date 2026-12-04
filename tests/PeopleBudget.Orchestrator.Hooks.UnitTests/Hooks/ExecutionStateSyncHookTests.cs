using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Hooks;

/// <summary>
/// SessionStart: quando o portal ja encerrou a execucao e sobrou <c>active-execution.json</c>
/// local, o hook LIMPA em vez de pedir que alguem limpe.
///
/// <para>Antes ele so avisava, e o aviso trazia uma receita impossivel (um script Python
/// apagado na RIC-76). Quem lia tentava, falhava e ignorava — o arquivo sobrevivia para a
/// proxima sessao e contaminava todo guardrail que consulta o estado. Foi assim que a
/// DRHOPERACAO-708 ficou aberta por dias.</para>
///
/// <para>Limpar aqui e seguro porque a decisao nao tem ambiguidade: o portal, que e a fonte
/// de verdade da execucao, ja disse que terminou.</para>
/// </summary>
public class ExecutionStateSyncHookTests
{
  private readonly IExecutionState _state = Substitute.For<IExecutionState>();
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();
  private readonly IActiveExecutionWriter _writer = Substitute.For<IActiveExecutionWriter>();
  private readonly IMessageTemplates _templates = new RepositoryMessageTemplates();

  private ExecutionStateSyncHook Hook() => new(_state, _api, _templates, _writer);

  private static HookPayload SessionStart() => new(HookEventName: "SessionStart");

  private void ExecucaoLocalAtiva(string executionId = "exec-1")
  {
    _state.HasActiveExecution.Returns(true);
    _state.ActiveIssue.Returns("ISS-1");
    _state.ExecutionId.Returns(executionId);
  }

  [Theory]
  [InlineData("completed")]
  [InlineData("cancelled")]
  [InlineData("failed")]
  [InlineData("rejected")]
  public void PortalEncerrado_LimpaOEstadoLocal(string status)
  {
    ExecucaoLocalAtiva();
    _api.GetExecution("exec-1").Returns(new ExecutionSnapshot(status, null, "act-1", 0));

    var decision = Hook().Execute(SessionStart());

    _writer.Received(1).Clear();
    Assert.Equal(EHookAction.Context, decision.Action);
    Assert.Contains("ZUMBI RESOLVIDO", decision.Message);
  }

  [Fact]
  public void PortalEmAndamento_NaoLimpaNada()
  {
    ExecucaoLocalAtiva();
    _api.GetExecution("exec-1").Returns(new ExecutionSnapshot("Running", "2", "act-1", 0));

    var decision = Hook().Execute(SessionStart());

    _writer.DidNotReceive().Clear();
    Assert.Equal(EHookAction.Context, decision.Action);
  }

  [Fact]
  public void PortalOffline_NaoLimpaNada()
  {
    ExecucaoLocalAtiva();
    _api.GetExecution("exec-1").Returns((ExecutionSnapshot?)null);

    var decision = Hook().Execute(SessionStart());

    _writer.DidNotReceive().Clear();
    Assert.Equal(EHookAction.Context, decision.Action);
  }

  [Fact]
  public void SemExecucaoLocal_NaoConsultaNemLimpa()
  {
    _state.HasActiveExecution.Returns(false);

    var decision = Hook().Execute(SessionStart());

    _writer.DidNotReceive().Clear();
    _api.DidNotReceive().GetExecution(Arg.Any<string>());
    Assert.Equal(EHookAction.Allow, decision.Action);
  }
}
