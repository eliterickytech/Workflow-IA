using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// RIC-227: o caminho one-shot lia a saida com ReadToEnd e so publicava depois que o
/// processo terminava. Como uma etapa leva 15 a 25 minutos, a trilha ficava vazia esse
/// tempo todo e a tela nao distinguia "trabalhando" de "travado".
/// </summary>
public class CliOutputPumpTests
{
  [Fact]
  public async Task PumpAsync_EmitsWhileReading_NotOnlyAtTheEnd()
  {
    var texto = new string('x', 10_000);
    using var reader = new StringReader(texto);
    var pedacos = new List<string>();

    var completo = await CliOutputPump.PumpAsync(reader, pedacos.Add);

    Assert.True(pedacos.Count > 1, "saida grande tem de sair em varios pedacos, nao num unico bloco final");
    Assert.Equal(texto, completo);
    Assert.Equal(texto, string.Concat(pedacos));
  }

  [Fact]
  public async Task PumpAsync_WithShortOutput_StillReturnsEverything()
  {
    using var reader = new StringReader("ok");
    var pedacos = new List<string>();

    var completo = await CliOutputPump.PumpAsync(reader, pedacos.Add);

    Assert.Equal("ok", completo);
    Assert.Equal(new[] { "ok" }, pedacos);
  }

  [Fact]
  public async Task PumpAsync_WithEmptyOutput_ReturnsEmptyWithoutEmitting()
  {
    using var reader = new StringReader(string.Empty);
    var pedacos = new List<string>();

    var completo = await CliOutputPump.PumpAsync(reader, pedacos.Add);

    Assert.Equal(string.Empty, completo);
    Assert.Empty(pedacos);
  }

  /// <summary>Consumidor com defeito nao pode fazer a execucao perder saida: a leitura
  /// segue e o texto completo continua chegando a quem chamou.</summary>
  [Fact]
  public async Task PumpAsync_WhenConsumerThrows_KeepsReadingAndReportsFailure()
  {
    var texto = new string('y', 9_000);
    using var reader = new StringReader(texto);
    var falhas = new List<Exception>();

    var completo = await CliOutputPump.PumpAsync(
      reader,
      _ => throw new InvalidOperationException("consumidor quebrado"),
      falhas.Add);

    Assert.Equal(texto, completo);
    Assert.NotEmpty(falhas);
    Assert.All(falhas, ex => Assert.IsType<InvalidOperationException>(ex));
  }

  /// <summary>Sequencias ANSI vao cruas: limpar aqui esconderia do log o que a CLI
  /// realmente emitiu.</summary>
  [Fact]
  public async Task PumpAsync_KeepsAnsiSequencesUntouched()
  {
    const string comAnsi = "[2J[Hlinha visivel";
    using var reader = new StringReader(comAnsi);

    var completo = await CliOutputPump.PumpAsync(reader, _ => { });

    Assert.Equal(comAnsi, completo);
  }
}
