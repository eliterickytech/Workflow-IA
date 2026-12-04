using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Cli;

/// <summary>
/// Trilha do stdout de uma sessao de CLI (RIC-118). Antes disso o output so existia
/// enquanto o SignalR estava conectado: quem abrisse a tela depois do fato via um painel
/// vazio, e o que a CLI fez se perdia.
///
/// Guarda o output INTEIRO ate um teto e, ao estourar, corta o MEIO — o inicio da o
/// contexto do que a CLI foi fazer e o fim carrega o erro, entao cortar as pontas seria
/// justamente jogar fora o util. Head e Tail ficam em campos separados para o documento
/// nunca crescer alem do teto (documento do Mongo morre em 16 MB).
/// </summary>
public class CliSessionLog : AggregateRoot<Guid>
{
  /// <summary>Marcador inserido entre Head e Tail quando houve corte.</summary>
  public const string TruncationMarker = "\r\n\r\n[... trecho do meio suprimido pelo teto de retencao ...]\r\n\r\n";

  /// <summary>Id da sessao no <c>ICliSessionManager</c> (chave do stream SignalR).</summary>
  public string SessionId { get; private set; } = default!;

  /// <summary>Atividade dona da sessao. A tela ao vivo busca por aqui.</summary>
  public Guid ActivityId { get; private set; }

  /// <summary>CLI que produziu o output (claude, codex, copilot, gemini).</summary>
  public string CliTool { get; private set; } = default!;

  public DateTime StartedAt { get; private set; }
  public DateTime? EndedAt { get; private set; }

  /// <summary>Exit code do processo. Null enquanto a sessao esta viva.</summary>
  public int? ExitCode { get; private set; }

  /// <summary>Comeco do output (contexto do que a CLI foi fazer).</summary>
  public string Head { get; private set; } = string.Empty;

  /// <summary>Fim do output (onde mora o erro). Rolante quando ha corte.</summary>
  public string Tail { get; private set; } = string.Empty;

  /// <summary>Total de caracteres observados, incluindo o que foi cortado.</summary>
  public long TotalChars { get; private set; }

  /// <summary>Houve corte do meio.</summary>
  public bool Truncated => TotalChars > Head.Length + Tail.Length;

  private CliSessionLog() { }

  public static CliSessionLog Start(string sessionId, Guid activityId, string cliTool, DateTime startedAt)
  {
    if (string.IsNullOrWhiteSpace(sessionId))
      throw new ArgumentException("SessionId obrigatorio.", nameof(sessionId));

    return new CliSessionLog
    {
      Id = Guid.NewGuid(),
      SessionId = sessionId.Trim(),
      ActivityId = activityId,
      CliTool = (cliTool ?? string.Empty).Trim(),
      StartedAt = startedAt.ToUniversalTime(),
    };
  }

  /// <summary>
  /// Acumula um chunk respeitando o teto. Enche o Head ate metade do teto; dali em
  /// diante o excedente vai para o Tail, que descarta pela esquerda — o meio e o que
  /// se perde.
  /// </summary>
  public void Append(string chunk, int maxChars)
  {
    if (string.IsNullOrEmpty(chunk)) return;
    if (maxChars <= 0) throw new ArgumentOutOfRangeException(nameof(maxChars));

    TotalChars += chunk.Length;

    var half = Math.Max(1, maxChars / 2);

    if (Head.Length < half)
    {
      var room = half - Head.Length;
      if (chunk.Length <= room)
      {
        Head += chunk;
        return;
      }

      Head += chunk[..room];
      chunk = chunk[room..];
    }

    var tail = Tail + chunk;
    Tail = tail.Length <= half ? tail : tail[^half..];
  }

  /// <summary>Fecha a sessao com o exit code do processo.</summary>
  public void Finish(int exitCode, DateTime endedAt)
  {
    ExitCode = exitCode;
    EndedAt = endedAt.ToUniversalTime();
  }

  /// <summary>Output para exibicao, com o marcador de corte quando houve supressao.</summary>
  public string Render() => Truncated ? Head + TruncationMarker + Tail : Head + Tail;
}
