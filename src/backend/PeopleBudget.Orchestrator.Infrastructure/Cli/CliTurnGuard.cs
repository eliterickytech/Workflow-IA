namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Decide QUANDO encerrar uma invocacao de CLI por excesso de voltas (RIC-271): junta o
/// <see cref="CliTurnCounter"/> ao teto configurado e dispara uma vez so.
///
/// <para>Separado do gerenciador de sessoes para ser testavel sem processo: o gerenciador so
/// repassa os pedacos de saida e, quando este guarda diz que estourou, encerra o processo.</para>
///
/// <para>Sem teto (zero) ou com ferramenta sem eventos validados, nunca dispara — e o
/// comportamento de antes, nao uma protecao silenciosamente ausente: o teto documenta para
/// quais CLIs vale.</para>
/// </summary>
public sealed class CliTurnGuard
{
  private readonly CliTurnCounter? _counter;
  private readonly int _limit;

  /// <param name="cliTool">Ferramenta da invocacao.</param>
  /// <param name="limit">Teto de voltas; zero ou negativo desliga.</param>
  public CliTurnGuard(string cliTool, int limit)
  {
    _limit = limit;
    _counter = limit > 0 ? CliTurnCounter.For(cliTool) : null;
  }

  /// <summary>Teto que foi estourado, ou null enquanto a invocacao segue dentro dele.</summary>
  public int? StoppedAtLimit { get; private set; }

  /// <summary>
  /// Consome um pedaco da saida. Devolve true UMA vez, no pedaco em que o teto foi passado —
  /// e o sinal para encerrar o processo. Depois disso nao conta mais nada.
  /// </summary>
  /// <param name="chunk">Pedaco recebido do processo.</param>
  public bool Observe(string chunk)
  {
    if (_counter is null || StoppedAtLimit is not null)
      return false;

    if (!CliTurnCounter.Exceeds(_counter.Observe(chunk), _limit))
      return false;

    StoppedAtLimit = _limit;
    return true;
  }
}
