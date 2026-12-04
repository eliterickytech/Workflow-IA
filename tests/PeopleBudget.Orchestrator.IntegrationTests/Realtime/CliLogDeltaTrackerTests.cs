using PeopleBudget.Orchestrator.API.Realtime;
using Xunit;

namespace PeopleBudget.Orchestrator.IntegrationTests.Realtime;

/// <summary>
/// RIC-208: a trilha da CLI do worker chega a tela por reemissao do que foi gravado.
/// Como cada flush entrega o documento INTEIRO, o que decide se o terminal mostra a
/// saida ou repete tudo de 3 em 3 segundos e o calculo do trecho novo.
/// </summary>
public class CliLogDeltaTrackerTests
{
  private const string Session = "sessao-1";

  [Fact]
  public void FirstRender_SendsEverything()
  {
    var tracker = new CliLogDeltaTracker();

    Assert.Equal("linha 1\n", tracker.Next(Session, "linha 1\n"));
  }

  [Fact]
  public void GrowingRender_SendsOnlyTheNewTail()
  {
    var tracker = new CliLogDeltaTracker();
    tracker.Next(Session, "linha 1\n");

    Assert.Equal("linha 2\n", tracker.Next(Session, "linha 1\nlinha 2\n"));
  }

  /// <summary>O flush acontece a cada 3s mesmo sem novidade; reenviar o documento
  /// inteiro faria o terminal repetir a execucao do zero.</summary>
  [Fact]
  public void UnchangedRender_SendsNothing()
  {
    var tracker = new CliLogDeltaTracker();
    tracker.Next(Session, "linha 1\n");

    Assert.Null(tracker.Next(Session, "linha 1\n"));
  }

  /// <summary>Com o teto de retencao o texto ENCOLHE (o meio e suprimido): nao ha
  /// sufixo a calcular, entao a sessao e re-sincronizada com aviso em vez de mandar
  /// um trecho invalido.</summary>
  [Fact]
  public void ShrinkingRender_ResyncsWithNotice()
  {
    var tracker = new CliLogDeltaTracker();
    tracker.Next(Session, new string('a', 500));

    Assert.Equal(CliLogDeltaTracker.TruncationNotice, tracker.Next(Session, new string('a', 100)));
    Assert.Equal("b", tracker.Next(Session, new string('a', 100) + "b"));
  }

  /// <summary>Um step = uma sessao: as contagens nao podem se misturar, senao o
  /// segundo step comeca cortando a propria saida.</summary>
  [Fact]
  public void SessionsAreTrackedIndependently()
  {
    var tracker = new CliLogDeltaTracker();
    tracker.Next("step-1", "saida longa do primeiro step\n");

    Assert.Equal("oi\n", tracker.Next("step-2", "oi\n"));
  }

  [Fact]
  public void ForgottenSession_StartsOver()
  {
    var tracker = new CliLogDeltaTracker();
    tracker.Next(Session, "linha 1\n");
    tracker.Forget(Session);

    Assert.Equal("linha 1\n", tracker.Next(Session, "linha 1\n"));
  }
}
