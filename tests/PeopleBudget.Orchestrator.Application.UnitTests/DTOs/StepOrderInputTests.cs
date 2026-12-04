using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.UnitTests.DTOs;

/// <summary>
/// Decomposicao da ordem decimal da borda em (etapa, turno) — RIC-254. A parte
/// fracionaria e lida como DIGITOS do turno, nao como fracao.
/// </summary>
public class StepOrderInputTests
{
  [Theory]
  [InlineData(1, 1, null)]
  [InlineData(2, 2, null)]
  public void OrdemInteira_NaoTemTurno(decimal order, int step, int? turn)
  {
    var (stepOrder, turnIndex) = StepOrderInput.Decompose(order);

    Assert.Equal(step, stepOrder);
    Assert.Equal(turn, turnIndex);
  }

  [Fact]
  public void OrdemComZeroDecimal_NaoTemTurno()
  {
    var (stepOrder, turnIndex) = StepOrderInput.Decompose(1.0m);

    Assert.Equal(1, stepOrder);
    Assert.Null(turnIndex);
  }

  [Theory]
  [InlineData("1.11", 1, 11)]
  [InlineData("1.15", 1, 15)]
  [InlineData("1.99", 1, 99)]
  [InlineData("2.1", 2, 1)]
  [InlineData("2.4", 2, 4)]
  [InlineData("3.5", 3, 5)]
  [InlineData("4.1", 4, 1)]
  [InlineData("4.2", 4, 2)]
  public void OrdemFracionaria_DecompoeEmEtapaETurno(string raw, int step, int turn)
  {
    var order = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

    var (stepOrder, turnIndex) = StepOrderInput.Decompose(order);

    Assert.Equal(step, stepOrder);
    Assert.Equal(turn, turnIndex);
  }

  [Fact]
  public void DigitosDoTurnoSaoLiterais_NaoFracao()
  {
    var umPontoUm = StepOrderInput.Decompose(2.1m);
    var umPontoOnze = StepOrderInput.Decompose(2.11m);

    Assert.Equal(1, umPontoUm.TurnIndex);
    Assert.Equal(11, umPontoOnze.TurnIndex);
  }

  [Theory]
  [InlineData("1")]
  [InlineData("1.11")]
  [InlineData("3.5")]
  [InlineData("0")]
  public void OrdemDaMesaRedonda_EhValida(string raw)
  {
    var order = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

    Assert.True(StepOrderInput.TryValidate(order, out var error));
    Assert.Null(error);
  }

  [Fact]
  public void OrdemNegativa_EhRecusada()
  {
    Assert.False(StepOrderInput.TryValidate(-1m, out var error));
    Assert.NotNull(error);
  }

  [Fact]
  public void TurnoAcimaDoMaximo_EhRecusadoComMotivo()
  {
    Assert.False(StepOrderInput.TryValidate(1.111m, out var error));
    Assert.Contains("turno", error!, StringComparison.OrdinalIgnoreCase);
  }
}
