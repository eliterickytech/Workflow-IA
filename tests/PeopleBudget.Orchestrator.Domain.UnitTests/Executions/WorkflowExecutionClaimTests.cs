using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Executions;

/// <summary>
/// Posse da execucao (RIC-119). O ponto delicado nao e o worker, e garantir que exatamente um
/// dono conduza cada execucao e que uma execucao cujo dono morreu seja encerrada em vez de ficar
/// pendurada — sem confundir com espera legitima de gate nem com execucao do modelo B.
/// </summary>
public class WorkflowExecutionClaimTests
{
  private static WorkflowExecution Queued()
    => WorkflowExecution.Enqueue(
      new WorkflowId(Guid.NewGuid()), "S", "DRH-1 - T", "contexto", new List<string>());

  private static WorkflowExecution ExternalCli()
    => WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRH-1 - T", "basic", DateTime.UtcNow);

  [Fact]
  public void Enqueue_NasceEnfileiradaEDirigidaPeloWorker()
  {
    var execution = Queued();

    Assert.Equal(EExecutionStatus.Pending, execution.Status);
    Assert.Equal(EExecutionDriver.Worker, execution.Driver);
    Assert.True(execution.IsQueued);
    Assert.Null(execution.ClaimedBy);
    Assert.NotNull(execution.QueuedAt);
  }

  /// <summary>
  /// Enquanto espera vaga a execucao ainda nao comecou. Sem isso, ela exibe um cronometro
  /// correndo desde a criacao — foi o que fez a orfa aparecer com "21:14:27" na tela.
  /// </summary>
  [Fact]
  public void Enfileirada_TemDuracaoZero()
  {
    Assert.Equal(TimeSpan.Zero, Queued().Duration);
  }

  [Fact]
  public void TryClaim_AssumeAPosseEComecaAContarDaReivindicacao()
  {
    var execution = Queued();
    var at = DateTime.UtcNow;

    var claimed = execution.TryClaim("worker-1", at);

    Assert.True(claimed);
    Assert.Equal(EExecutionStatus.Running, execution.Status);
    Assert.Equal("worker-1", execution.ClaimedBy);
    Assert.Equal(at.ToUniversalTime(), execution.StartedAt);
    Assert.False(execution.IsQueued);
  }

  /// <summary>Segunda reivindicacao nao pode passar: um dono por execucao.</summary>
  [Fact]
  public void TryClaim_DuasVezes_SoAPrimeiraVence()
  {
    var execution = Queued();

    Assert.True(execution.TryClaim("worker-1", DateTime.UtcNow));
    Assert.False(execution.TryClaim("worker-2", DateTime.UtcNow));
    Assert.Equal("worker-1", execution.ClaimedBy);
  }

  /// <summary>Modelo B e conduzido por uma CLI externa viva; reivindica-la mataria a orquestracao.</summary>
  [Fact]
  public void TryClaim_ExecucaoDoModeloB_NaoEReivindicada()
  {
    var execution = ExternalCli();

    Assert.Equal(EExecutionDriver.ExternalCli, execution.Driver);
    Assert.False(execution.IsQueued);
    Assert.False(execution.TryClaim("worker-1", DateTime.UtcNow));
  }

  [Fact]
  public void IsClaimExpired_ComSinalDeVidaRecente_NaoVence()
  {
    var execution = Queued();
    execution.TryClaim("worker-1", DateTime.UtcNow);

    Assert.False(execution.IsClaimExpired(DateTime.UtcNow, TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public void IsClaimExpired_SemSinalDeVidaAlemDoPrazo_Vence()
  {
    var execution = Queued();
    execution.TryClaim("worker-1", DateTime.UtcNow.AddMinutes(-30));

    Assert.True(execution.IsClaimExpired(DateTime.UtcNow, TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public void Heartbeat_RenovaAPosse()
  {
    var execution = Queued();
    execution.TryClaim("worker-1", DateTime.UtcNow.AddMinutes(-30));

    execution.Heartbeat(DateTime.UtcNow);

    Assert.False(execution.IsClaimExpired(DateTime.UtcNow, TimeSpan.FromMinutes(5)));
  }

  /// <summary>
  /// Gate HITL e espera legitima: ninguem esta trabalhando, mas tambem ninguem abandonou.
  /// Confundir isso com orfandade cancelaria uma aprovacao que esta esperando o operador.
  /// </summary>
  [Fact]
  public void IsClaimExpired_AguardandoAprovacao_NuncaVence()
  {
    var execution = Queued();
    execution.TryClaim("worker-1", DateTime.UtcNow.AddMinutes(-30));
    execution.AwaitApproval("aguardando o operador");

    Assert.False(execution.IsClaimExpired(DateTime.UtcNow, TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public void FailByInterruption_MarcaNaturezaPropriaELiberaAPosse()
  {
    var execution = Queued();
    execution.TryClaim("worker-1", DateTime.UtcNow.AddMinutes(-30));

    execution.FailByInterruption("interrompida por reinicio do worker", DateTime.UtcNow);

    Assert.Equal(EExecutionStatus.Failed, execution.Status);
    Assert.Equal(EExecutionFailureKind.Interrupted, execution.FailureKind);
    Assert.Null(execution.ClaimedBy);
    Assert.NotNull(execution.CompletedAt);
  }

  /// <summary>
  /// Falha de execucao NAO pode se confundir com interrupcao de infraestrutura — senao a metrica
  /// de falha mistura defeito do workflow com restart de processo.
  /// </summary>
  [Fact]
  public void Fail_MarcaFalhaDeExecucaoENaoDeInterrupcao()
  {
    var execution = Queued();
    execution.TryClaim("worker-1", DateTime.UtcNow);

    execution.Fail("a CLI terminou com exit code 1");

    Assert.Equal(EExecutionFailureKind.Execution, execution.FailureKind);
  }
}
