using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Quando encerrar a invocacao por excesso de voltas (RIC-271): dispara uma vez, no pedaco em
/// que o teto foi passado, e nunca quando o teto esta desligado ou a ferramenta nao tem eventos.
/// </summary>
public class CliTurnGuardTests
{
  private static IEnumerable<string> Lines(string sample)
    => sample.Split('\n', StringSplitOptions.RemoveEmptyEntries);

  [Fact]
  public void PassingTheLimit_TripsExactlyOnceAndRecordsIt()
  {
    var guard = new CliTurnGuard("claude", limit: 1);

    var trips = Lines(CliStreamSamples.Claude).Count(guard.Observe);

    Assert.Equal(1, trips);
    Assert.Equal(1, guard.StoppedAtLimit);
  }

  [Fact]
  public void WithinTheLimit_NeverTrips()
  {
    var guard = new CliTurnGuard("claude", limit: 2);

    Assert.DoesNotContain(Lines(CliStreamSamples.Claude), guard.Observe);
    Assert.Null(guard.StoppedAtLimit);
  }

  [Fact]
  public void LimitOff_NeverTrips()
  {
    var guard = new CliTurnGuard("gemini", limit: 0);

    Assert.DoesNotContain(Lines(CliStreamSamples.Gemini), guard.Observe);
    Assert.Null(guard.StoppedAtLimit);
  }

  [Fact]
  public void ToolWithoutEvents_NeverTrips()
  {
    var guard = new CliTurnGuard("codex", limit: 1);

    Assert.False(guard.Observe(CliStreamSamples.Claude));
    Assert.Null(guard.StoppedAtLimit);
  }
}
