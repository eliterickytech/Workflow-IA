using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Contagem de voltas ao vivo (RIC-271). O que precisa ficar provado: o numero bate com o que a
/// propria CLI reporta no fim, e continua batendo quando a saida chega picada em qualquer ponto
/// — que e como o PTY entrega.
/// </summary>
public class CliTurnCounterTests
{
  private static int CountAll(string tool, string output)
    => CliTurnCounter.For(tool)!.Observe(output);

  private static int CountInChunks(string tool, string output, int size)
  {
    var counter = CliTurnCounter.For(tool)!;
    var turns = 0;
    for (var index = 0; index < output.Length; index += size)
      turns = counter.Observe(output.Substring(index, Math.Min(size, output.Length - index)));
    return turns;
  }

  /// <summary>3 eventos de assistant, 2 mensagens: conta mensagem, como o <c>num_turns</c>.</summary>
  [Fact]
  public void Claude_CountsDistinctMessages_MatchingReportedTurns()
    => Assert.Equal(2, CountAll("claude", CliStreamSamples.Claude));

  [Fact]
  public void Gemini_CountsToolUsesPlusTheAnswer_MatchingToolCallsPlusOne()
    => Assert.Equal(2, CountAll("gemini", CliStreamSamples.Gemini));

  /// <summary>Pedacos de 1, 7 e 64 caracteres partem os marcadores em todo ponto possivel.</summary>
  [Theory]
  [InlineData("claude", 1)]
  [InlineData("claude", 7)]
  [InlineData("claude", 64)]
  [InlineData("gemini", 1)]
  [InlineData("gemini", 7)]
  [InlineData("gemini", 64)]
  public void SplitOutput_CountsTheSameAsWholeOutput(string tool, int size)
  {
    var sample = tool == "claude" ? CliStreamSamples.Claude : CliStreamSamples.Gemini;

    Assert.Equal(CountAll(tool, sample), CountInChunks(tool, sample, size));
  }

  /// <summary>Quebra de linha inserida pelo PTY no meio do marcador nao pode esconder a volta.</summary>
  [Fact]
  public void LineBreakInsideMarker_StillCounts()
  {
    const string broken = "{\"type\":\"assistant\",\"message\":{\"id\":\"msg_01A\r\nBC\",\"role\":\"assistant\"}}";

    Assert.Equal(1, CountAll("claude", broken));
  }

  /// <summary>O mesmo texto dentro da saida de uma ferramenta vem escapado e nao e volta.</summary>
  [Fact]
  public void MarkerInsideToolOutput_IsNotATurn()
  {
    const string toolOutput =
      "{\"type\":\"user\",\"message\":{\"content\":[{\"type\":\"tool_result\",\"content\":\"{\\\"id\\\":\\\"msg_FAKE\\\"} {\\\"type\\\":\\\"tool_use\\\"}\"}]}}";

    Assert.Equal(0, CountAll("claude", toolOutput));
    Assert.Equal(0, CountAll("gemini", toolOutput));
  }

  [Theory]
  [InlineData("codex")]
  [InlineData("copilot")]
  public void ToolWithoutValidatedEvents_HasNoCounter(string tool)
    => Assert.Null(CliTurnCounter.For(tool));

  [Theory]
  [InlineData(61, 60, true)]
  [InlineData(60, 60, false)]
  [InlineData(500, 0, false)]
  [InlineData(500, -1, false)]
  public void Exceeds_OnlyAboveAPositiveLimit(int turns, int limit, bool expected)
    => Assert.Equal(expected, CliTurnCounter.Exceeds(turns, limit));
}
