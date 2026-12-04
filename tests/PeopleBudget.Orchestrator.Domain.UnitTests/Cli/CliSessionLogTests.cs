using PeopleBudget.Orchestrator.Domain.Aggregates.Cli;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Cli;

/// <summary>
/// O teto existe porque stdout de CLI e volumoso e o documento do Mongo morre em 16 MB.
/// O corte tem que cair no MEIO: o inicio diz o que a CLI foi fazer e o fim carrega o
/// erro — cortar as pontas seria jogar fora exatamente o que se usa para diagnosticar.
/// </summary>
public class CliSessionLogTests
{
  private static CliSessionLog NewLog()
    => CliSessionLog.Start("sess-1", Guid.NewGuid(), "claude", DateTime.UtcNow);

  [Fact]
  public void Append_AbaixoDoTeto_PreservaOOutputInteiro()
  {
    var log = NewLog();

    log.Append("linha 1\n", 100);
    log.Append("linha 2\n", 100);

    Assert.False(log.Truncated);
    Assert.Equal("linha 1\nlinha 2\n", log.Render());
    Assert.Equal(16, log.TotalChars);
  }

  [Fact]
  public void Append_AcimaDoTeto_MantemInicioEFimECortaOMeio()
  {
    var log = NewLog();

    log.Append(new string('A', 10), 20);
    log.Append(new string('M', 500), 20);
    log.Append(new string('Z', 10), 20);

    Assert.True(log.Truncated);
    Assert.StartsWith(new string('A', 10), log.Render());
    Assert.EndsWith(new string('Z', 10), log.Render());
    Assert.Contains("suprimido", log.Render());
    Assert.Equal(520, log.TotalChars);
  }

  /// <summary>Head e Tail juntos nunca passam do teto — e essa a garantia que
  /// impede o documento de crescer sem limite.</summary>
  [Fact]
  public void Append_NuncaGuardaMaisQueOTeto()
  {
    var log = NewLog();
    const int max = 64;

    for (var i = 0; i < 200; i++)
      log.Append($"chunk {i} com texto suficiente para estourar\n", max);

    Assert.True(log.Head.Length + log.Tail.Length <= max);
    Assert.True(log.TotalChars > max);
  }

  [Fact]
  public void Append_ChunkVazio_NaoAlteraNada()
  {
    var log = NewLog();
    log.Append("x", 10);

    log.Append("", 10);

    Assert.Equal(1, log.TotalChars);
    Assert.Equal("x", log.Render());
  }

  [Fact]
  public void Finish_GravaExitCodeEFim()
  {
    var log = NewLog();

    log.Finish(1, DateTime.UtcNow);

    Assert.Equal(1, log.ExitCode);
    Assert.NotNull(log.EndedAt);
  }

  [Fact]
  public void Start_SemSessionId_Falha()
  {
    Assert.Throws<ArgumentException>(
      () => CliSessionLog.Start("  ", Guid.NewGuid(), "claude", DateTime.UtcNow));
  }
}
