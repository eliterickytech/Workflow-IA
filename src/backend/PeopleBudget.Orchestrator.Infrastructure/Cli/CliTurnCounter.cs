using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Conta as voltas de uma invocacao de CLI ENQUANTO ela roda, a partir dos eventos do
/// <c>stream-json</c> (RIC-271).
///
/// <para>Existe porque o custo segue voltas vezes janela acumulada, e as voltas acontecem
/// DENTRO de um step: 103 do ExpertDeveloper na DRHORCAMENTO-9532, 57 do SystemsArchitect em
/// 09/08. Com o envelope unico do fim, o numero de voltas so era conhecido depois de pago. Aqui
/// ele e conhecido a cada evento, e quem chama decide encerrar o processo.</para>
///
/// <para>O que e "volta" em cada ferramenta, conferido com amostra real em 23/09/2026:</para>
/// <list type="bullet">
///   <item><b>claude</b>: cada mensagem do assistant, identificada pelo <c>id</c>
///   <c>msg_...</c>. Uma mesma mensagem chega em varios eventos (um por bloco: raciocinio,
///   chamada de ferramenta), por isso conta-se id distinto, e nao evento — a amostra teve 3
///   eventos de assistant e <c>num_turns</c> 2.</item>
///   <item><b>gemini</b>: cada <c>tool_use</c>, mais a resposta final. Bate com o
///   <c>tool_calls + 1</c> do evento de resultado.</item>
/// </list>
///
/// <para>Os marcadores so casam como chave JSON de nivel de evento: o mesmo texto dentro de uma
/// string (a saida de uma ferramenta, por exemplo) vem com as aspas escapadas e nao casa.</para>
///
/// <para>Recebe a saida em pedacos arbitrarios, como o PTY entrega. Guarda o final do pedaco
/// anterior para achar o marcador partido entre dois pedacos, sem reler a saida inteira a cada
/// evento.</para>
/// </summary>
public sealed partial class CliTurnCounter
{
  private const int CarryLength = 96;

  private readonly bool _isClaude;
  private readonly bool _isKiro;
  private readonly StringBuilder _kiroLine = new();
  private readonly HashSet<string> _kiroIds = new(StringComparer.Ordinal);
  private readonly HashSet<string> _messageIds = new(StringComparer.Ordinal);
  private int _toolUses;
  private bool _sawAnswer;
  private string _carry = string.Empty;

  private CliTurnCounter(bool isClaude, bool isKiro = false) { _isClaude = isClaude; _isKiro = isKiro; }

  /// <summary>Contador para a ferramenta, ou null quando ela nao emite eventos validados.</summary>
  /// <param name="cliTool">Ferramenta da invocacao.</param>
  public static CliTurnCounter? For(string cliTool)
    => cliTool.ToLowerInvariant() switch
    {
      "claude" => new CliTurnCounter(isClaude: true),
      "gemini" => new CliTurnCounter(isClaude: false),
      "kiro" => new CliTurnCounter(isClaude: false, isKiro: true),
      _ => null,
    };

  /// <summary>Voltas vistas ate agora.</summary>
  public int Turns => _isKiro ? _kiroIds.Count : _isClaude ? _messageIds.Count : _toolUses + (_sawAnswer ? 1 : 0);

  /// <summary>Consome mais um pedaco da saida e devolve as voltas vistas ate aqui.</summary>
  /// <param name="chunk">Pedaco recebido do processo, em qualquer ponto de corte.</param>
  public int Observe(string chunk)
  {
    if (string.IsNullOrEmpty(chunk))
      return Turns;

    if (_isKiro)
    {
      foreach (var character in chunk)
      {
        if (character == '\n')
        {
          ObserveKiroLine(_kiroLine.ToString());
          _kiroLine.Clear();
        }
        else if (_kiroLine.Length < 256_000) _kiroLine.Append(character);
      }
      return Turns;
    }
    var text = _carry + chunk
      .Replace("\r", string.Empty, StringComparison.Ordinal)
      .Replace("\n", string.Empty, StringComparison.Ordinal);
    var alreadySeen = _carry.Length;

    if (_isClaude)
    {
      foreach (Match match in ClaudeMessageId().Matches(text))
        _messageIds.Add(match.Groups[1].Value);
    }
    else
    {
      foreach (Match match in GeminiToolUse().Matches(text))
        if (match.Index + match.Length > alreadySeen)
          _toolUses++;

      _sawAnswer = _sawAnswer || GeminiAnswer().IsMatch(text);
    }

    _carry = text.Length <= CarryLength ? text : text[^CarryLength..];
    return Turns;
  }

  /// <summary>
  /// A invocacao passou do teto? Zero ou negativo desliga — nao e "teto de zero voltas", que
  /// impediria qualquer resposta.
  /// </summary>
  /// <param name="turns">Voltas vistas.</param>
  /// <param name="limit">Teto configurado.</param>
  public static bool Exceeds(int turns, int limit) => limit > 0 && turns > limit;

  private void ObserveKiroLine(string line)
  {
    try
    {
      using var document = JsonDocument.Parse(line);
      var root = document.RootElement;
      if (root.GetProperty("type").GetString() != "sessionUpdate") return;
      var update = root.GetProperty("data").GetProperty("update");
      var kind = update.GetProperty("sessionUpdate").GetString();
      if (kind == "tool_call" && update.TryGetProperty("toolCallId", out var id))
        _kiroIds.Add("tool:" + id.GetString());
      if (update.TryGetProperty("_meta", out var meta) && meta.TryGetProperty("kiro", out var kiro)
        && kiro.TryGetProperty("kind", out var metaKind) && metaKind.GetString() == "turn_completion"
        && kiro.TryGetProperty("executionId", out var turn)) _kiroIds.Add("turn:" + turn.GetString());
    }
    catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException) { }
  }

  [GeneratedRegex("\"id\":\"(msg_[A-Za-z0-9]+)\"")]
  private static partial Regex ClaudeMessageId();

  [GeneratedRegex("\"type\":\"tool_use\"")]
  private static partial Regex GeminiToolUse();

  [GeneratedRegex("\"role\":\"assistant\"")]
  private static partial Regex GeminiAnswer();
}
