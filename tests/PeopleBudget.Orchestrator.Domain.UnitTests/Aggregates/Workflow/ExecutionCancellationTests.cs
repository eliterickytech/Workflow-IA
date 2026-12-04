using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Cancelamento de execucao (RIC-227, Frente 6).
///
/// Nao havia como parar: o unico caminho era editar o banco na mao, e o worker sobrescrevia o
/// status ao encerrar — "Cancelada" virava "Falhou" segundos depois. Sem isso, uma execucao que
/// ja se sabe errada custa o tempo inteiro dela: em 03/08 foram tres tentativas de 60 minutos
/// numa falha conhecida desde a primeira.
/// </summary>
public class ExecutionCancellationTests
{
  private static WorkflowExecutionAggregate Running()
  {
    var execution = WorkflowExecutionAggregate.Enqueue(
      new WorkflowId(Guid.NewGuid()), "S1", "DRH-1 - t", "ctx", new List<string>());
    execution.TryClaim("worker-1", DateTime.UtcNow);
    return execution;
  }

  [Fact]
  public void CancelRequested_RecordsReasonAndWho()
  {
    var execution = Running();
    var actor = Guid.NewGuid();

    execution.CancelRequested("Provider errado no disparo.", actor);

    Assert.Equal(EExecutionStatus.Cancelled, execution.Status);
    Assert.Equal("Provider errado no disparo.", execution.FailureReason);
    Assert.Equal(actor, execution.CancelledBy);
    Assert.NotNull(execution.CompletedAt);
  }

  /// <summary>
  /// A posse e solta: execucao cancelada com dono e heartbeat antigos ficaria elegivel para
  /// readocao e o worker a encerraria de novo, agora como interrompida.
  /// </summary>
  [Fact]
  public void CancelRequested_ReleasesTheClaim()
  {
    var execution = Running();

    execution.CancelRequested("parar");

    Assert.Null(execution.ClaimedBy);
    Assert.Null(execution.ClaimedAt);
    Assert.Null(execution.ClaimHeartbeatAt);
  }

  /// <summary>Passo em andamento nao pode ficar aberto para sempre na timeline.</summary>
  [Fact]
  public void CancelRequested_ClosesOpenStepRuns()
  {
    var execution = Running();
    execution.StartStepRun(Guid.NewGuid(), "ProductOwner", 1, DateTime.UtcNow);

    execution.CancelRequested("parar");

    Assert.All(execution.StepRuns, run => Assert.NotNull(run.EndedAt));
  }

  /// <summary>
  /// Cancelar o que ja terminou nao muda nada: sobrescrever um desfecho real por um clique
  /// atrasado apagaria o que de fato aconteceu.
  /// </summary>
  [Fact]
  public void CancelRequested_OnCompletedExecution_KeepsTheRealOutcome()
  {
    var execution = Running();
    execution.Complete();
    var completedAt = execution.CompletedAt;

    execution.CancelRequested("tarde demais");

    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(completedAt, execution.CompletedAt);
    Assert.Null(execution.CancelledBy);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void CancelRequested_WithoutReason_UsesReadableDefault(string reason)
  {
    var execution = Running();

    execution.CancelRequested(reason);

    Assert.False(string.IsNullOrWhiteSpace(execution.FailureReason));
  }

  [Fact]
  public void IsInTerminalState_DistinguishesOpenFromClosed()
  {
    var running = Running();
    Assert.False(running.IsInTerminalState);

    running.CancelRequested("parar");
    Assert.True(running.IsInTerminalState);
  }

  /// <summary>
  /// RETOMAR nao reinicia o relogio (RIC-227, Frente 6). A execucao volta para a fila a cada
  /// gate aprovado; reescrever o inicio a cada posse fazia a duracao exibida ser so a do
  /// ultimo trecho — uma execucao das 13:33 as 17:36 aparecia como "17 min".
  /// </summary>
  [Fact]
  public void TryClaim_OnResume_KeepsTheOriginalStart()
  {
    var execution = Running();
    execution.StartStepRun(Guid.NewGuid(), "ProductOwner", 1, DateTime.UtcNow);
    var originalStart = execution.StartedAt;

    execution.RequeueForWorker();
    execution.TryClaim("worker-1", DateTime.UtcNow.AddHours(2));

    Assert.Equal(originalStart, execution.StartedAt);
  }

  /// <summary>Na PRIMEIRA posse o relogio comeca na reivindicacao: tempo de fila nao e tempo
  /// de trabalho.</summary>
  [Fact]
  public void TryClaim_FirstTime_StartsCountingFromTheClaim()
  {
    var execution = WorkflowExecutionAggregate.Enqueue(
      new WorkflowId(Guid.NewGuid()), "S1", "DRH-2 - t", "ctx", new List<string>());
    var claimedAt = DateTime.UtcNow.AddMinutes(5);

    execution.TryClaim("worker-1", claimedAt);

    Assert.Equal(claimedAt.ToUniversalTime(), execution.StartedAt);
  }
}
