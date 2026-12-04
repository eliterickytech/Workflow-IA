using System.Collections.Concurrent;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Guarda quanto de cada sessao de CLI ja foi empurrado para a tela e devolve so o
/// TRECHO NOVO (RIC-208). Sem isto, cada flush da trilha reenviaria o documento
/// inteiro — que pode chegar a centenas de milhares de caracteres — e o terminal
/// repetiria tudo do inicio a cada 3 segundos.
///
/// Quando o teto de retencao corta o meio, o texto renderizado ENCOLHE; nesse caso
/// nao da para calcular sufixo, entao a sessao e re-sincronizada com um aviso em vez
/// de mandar lixo para o terminal.
/// </summary>
public sealed class CliLogDeltaTracker
{
  public const string TruncationNotice =
    "\r\n[trilha reduzida pelo teto de retencao; o meio foi suprimido]\r\n";

  private readonly ConcurrentDictionary<string, int> _sent = new();

  /// <summary>Trecho a enviar para a sessao, ou null quando nao ha novidade.</summary>
  public string? Next(string sessionId, string rendered)
  {
    var alreadySent = _sent.GetValueOrDefault(sessionId, 0);

    if (rendered.Length < alreadySent)
    {
      _sent[sessionId] = rendered.Length;
      return TruncationNotice;
    }

    if (rendered.Length == alreadySent) return null;

    _sent[sessionId] = rendered.Length;
    return rendered[alreadySent..];
  }

  /// <summary>Esquece a sessao encerrada — o contador nao precisa sobreviver a ela.</summary>
  public void Forget(string sessionId) => _sent.TryRemove(sessionId, out _);
}
