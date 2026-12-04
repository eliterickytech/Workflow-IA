using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Turnos de mesa redonda no mesmo step (RIC-254): fechar ou repetir um turno tem de
/// atingir O TURNO, nao o ultimo run aberto do mesmo agente na mesma etapa.
/// </summary>
public class ExecutionStepRunTurnTests
{
  private const string Agent = "RoundtableFacilitator";

  private static WorkflowExecution NewRunning()
    => WorkflowExecution.Start(
      WorkflowId.CreateNew(), "sprint-1", "DRH-1 - Titulo", new List<string> { "ui" });

  [Fact]
  public void TurnosDiferentes_CriamRunsDiferentes()
  {
    var sut = NewRunning();

    sut.StartStepRun(null, Agent, 1, turnIndex: 11);
    sut.StartStepRun(null, Agent, 1, turnIndex: 15);

    Assert.Equal(2, sut.StepRuns.Count(r => r.StepOrder == 1));
  }

  [Fact]
  public void MesmoTurnoDuasVezes_ReaproveitaORunAberto()
  {
    var sut = NewRunning();

    var first = sut.StartStepRun(null, Agent, 1, turnIndex: 11);
    var second = sut.StartStepRun(null, Agent, 1, turnIndex: 11);

    Assert.Same(first, second);
  }

  [Fact]
  public void FecharUmTurno_NaoFechaOOutro()
  {
    var sut = NewRunning();
    var turn11 = sut.StartStepRun(null, Agent, 1, turnIndex: 11);
    var turn15 = sut.StartStepRun(null, Agent, 1, turnIndex: 15);

    sut.EndStepRun(null, Agent, 1, turnIndex: 15);

    Assert.Null(turn11.EndedAt);
    Assert.NotNull(turn15.EndedAt);
  }

  [Fact]
  public void RetryDeUmTurno_NaoContaNoOutro()
  {
    var sut = NewRunning();
    var turn11 = sut.StartStepRun(null, Agent, 1, turnIndex: 11);
    var turn15 = sut.StartStepRun(null, Agent, 1, turnIndex: 15);

    sut.RecordStepRetry(null, Agent, 1, "falhou", turnIndex: 15);

    Assert.Equal(0, turn11.Retries);
    Assert.Equal(1, turn15.Retries);
  }

  [Fact]
  public void FecharSemTurno_PreferersRunSemTurno()
  {
    var sut = NewRunning();
    var comTurno = sut.StartStepRun(null, Agent, 1, turnIndex: 11);
    var semTurno = sut.StartStepRun(null, Agent, 1);

    sut.EndStepRun(null, Agent, 1);

    Assert.Null(comTurno.EndedAt);
    Assert.NotNull(semTurno.EndedAt);
  }

  [Fact]
  public void FecharSemTurno_CaiNoRunComTurnoQuandoENoUnico()
  {
    var sut = NewRunning();
    var comTurno = sut.StartStepRun(null, Agent, 1, turnIndex: 11);

    sut.EndStepRun(null, Agent, 1);

    Assert.NotNull(comTurno.EndedAt);
    Assert.Single(sut.StepRuns);
  }

  [Fact]
  public void FecharTurnoInexistente_CriaRunJaTerminadoComOTurno()
  {
    var sut = NewRunning();

    sut.EndStepRun(null, Agent, 1, turnIndex: 7);

    var run = Assert.Single(sut.StepRuns);
    Assert.Equal(7, run.TurnIndex);
    Assert.NotNull(run.EndedAt);
  }
}
