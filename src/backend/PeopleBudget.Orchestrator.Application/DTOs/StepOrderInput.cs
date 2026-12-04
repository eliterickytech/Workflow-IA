using System.Globalization;

namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>
/// Traducao da ordem de step recebida na BORDA (decimal) para o par que o dominio
/// entende: etapa inteira + turno.
///
/// <para>A Mesa Redonda do <c>workflow-sdd-simple</c> fala em ordem fracionaria
/// (<c>1.11</c>, <c>1.15</c>, <c>2.1</c>, <c>3.5</c>), enquanto a ordem de step no dominio
/// e inteira e consecutiva desde a <c>M236_IntegerStepOrders</c> — de proposito: o
/// encoding x10 anterior fazia o step 3.5 rodar depois do PO Final. Aceitar
/// <c>decimal</c> so aqui preserva o vocabulario de quem chama sem reintroduzir ordem
/// fracionaria no agregado.</para>
///
/// <para>A parte fracionaria e lida como DIGITOS LITERAIS, nao como fracao: <c>1.11</c> e
/// o turno 11 da etapa 1 e <c>2.1</c> e o turno 1 da etapa 2. E por isso que a escala do
/// decimal importa e <c>2.10</c> significaria turno 10, nao turno 1 — quem escreve a ordem
/// escreve o numero do turno.</para>
/// </summary>
public static class StepOrderInput
{
  /// <summary>Turno maximo aceito. Duas casas cobrem a Mesa Redonda (ate 99 turnos)
  /// e barram entrada acidental com precisao de ponto flutuante.</summary>
  public const int MaxTurnIndex = 99;

  /// <summary>
  /// Decompoe a ordem da borda em (etapa, turno). Turno null quando a ordem e inteira
  /// (<c>1</c> ou <c>1.0</c>), que e o caso de todo step comum.
  /// </summary>
  /// <param name="order">Ordem como veio da borda, possivelmente fracionaria.</param>
  public static (int StepOrder, int? TurnIndex) Decompose(decimal order)
  {
    var whole = decimal.Truncate(order);
    var stepOrder = (int)whole;

    var scale = FractionDigits(order);
    if (scale == 0) return (stepOrder, null);

    var fraction = decimal.Abs(order - whole);
    var turn = (int)(fraction * Pow10(scale));

    return turn == 0 ? (stepOrder, null) : (stepOrder, turn);
  }

  /// <summary>
  /// Ordem valida na borda: nao negativa e com turno dentro de <see cref="MaxTurnIndex"/>.
  /// Separada de <see cref="Decompose"/> para o controller responder 400 com motivo em vez
  /// de deixar o agregado receber um turno absurdo.
  /// </summary>
  /// <param name="order">Ordem como veio da borda.</param>
  /// <param name="error">Motivo da recusa, quando invalida.</param>
  public static bool TryValidate(decimal order, out string? error)
  {
    if (order < 0)
    {
      error = "stepOrder nao pode ser negativo.";
      return false;
    }

    var (_, turn) = Decompose(order);
    if (turn is > MaxTurnIndex)
    {
      error = $"stepOrder '{order.ToString(CultureInfo.InvariantCulture)}' tem turno acima de {MaxTurnIndex}; "
        + "use no maximo duas casas decimais (ex.: 1.11 = etapa 1, turno 11).";
      return false;
    }

    error = null;
    return true;
  }

  /// <summary>Quantidade de casas decimais declaradas no valor (escala do decimal).</summary>
  private static int FractionDigits(decimal value)
    => (decimal.GetBits(value)[3] >> 16) & 0xFF;

  private static decimal Pow10(int exponent)
  {
    var result = 1m;
    for (var i = 0; i < exponent; i++) result *= 10m;
    return result;
  }
}
