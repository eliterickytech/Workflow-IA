using System.Text;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Shell;

/// <summary>
/// Extrai os arquivos que uma linha de shell ESCREVE — PURO (string -> caminhos).
///
/// <para>Existe porque os guards de escrita cobriam <c>Write</c>/<c>Edit</c> e nao
/// <c>Bash</c> (RIC-254): bloqueado numa ponta, bastava gravar com
/// <c>cat &gt; arquivo &lt;&lt;EOF</c> pela outra. Guardrail que cobre so parte das
/// ferramentas de escrita e advisory, nao enforcement.</para>
///
/// <para>LEITURA NUNCA E ALVO: <c>cat</c>, <c>grep</c> e <c>sed -n</c> nao produzem
/// nenhum caminho aqui — quem le nao precisa de escopo nem de atividade aberta.</para>
///
/// <para>GAP RESIDUAL CONHECIDO: escrita indireta (<c>python -c</c>, <c>node -e</c>,
/// script que grava por conta propria, heredoc passado a um interpretador) nao e
/// detectavel estaticamente e passa. O objetivo aqui e fechar o caminho de menor
/// resistencia, nao provar impossibilidade.</para>
/// </summary>
public static class ShellWriteTargets
{
  /// <summary>Destinos que nao sao arquivo de verdade e nunca contam como escrita.</summary>
  private static readonly string[] NullSinks =
  [
    "/dev/null", "/dev/stdout", "/dev/stderr", "nul", "nul:",
  ];

  /// <summary>Comandos cujo ULTIMO argumento livre e o destino.</summary>
  private static readonly string[] LastArgIsDestination = ["cp", "mv", "install"];

  /// <summary>
  /// Caminhos escritos pela linha, na ordem em que aparecem, sem duplicatas.
  /// Vazio quando a linha so le.
  /// </summary>
  /// <param name="command">Linha de comando crua do payload do harness.</param>
  public static IReadOnlyList<string> Extract(string? command)
  {
    var targets = new List<string>();
    if (string.IsNullOrWhiteSpace(command)) return targets;

    foreach (var segment in ShellCommandParser.SplitSegments(command))
    {
      var tokens = ShellCommandParser.Tokenize(PadRedirects(segment));
      CollectRedirects(tokens, targets);
      CollectCommandTargets(tokens, targets);
    }

    return targets.Distinct(StringComparer.Ordinal).ToList();
  }

  /// <summary>
  /// Separa os operadores de redirecionamento do texto colado neles para o tokenizador
  /// enxerga-los, respeitando aspas: <c>cat &gt;f</c> e <c>cat &gt; f</c> viram a mesma
  /// sequencia de tokens.
  /// </summary>
  private static string PadRedirects(string segment)
  {
    var sb = new StringBuilder(segment.Length + 16);
    char? quote = null;

    for (var i = 0; i < segment.Length; i++)
    {
      var ch = segment[i];

      if (quote is not null)
      {
        sb.Append(ch);
        if (ch == quote) quote = null;
        continue;
      }
      if (ch is '"' or '\'')
      {
        quote = ch;
        sb.Append(ch);
        continue;
      }

      if (ch == '>')
      {
        var doubled = i + 1 < segment.Length && segment[i + 1] == '>';
        sb.Append(' ').Append(doubled ? ">>" : ">").Append(' ');
        if (doubled) i++;

        if (i + 1 < segment.Length && segment[i + 1] == '&')
        {
          sb.Append('&');
          i++;
        }
        continue;
      }

      sb.Append(ch);
    }

    return sb.ToString();
  }

  /// <summary>Alvos de <c>&gt;</c> e <c>&gt;&gt;</c>, ignorando duplicacao de descritor
  /// (<c>2&gt;&amp;1</c>) e sumidouros.</summary>
  private static void CollectRedirects(List<string> tokens, List<string> targets)
  {
    for (var i = 0; i < tokens.Count - 1; i++)
    {
      if (tokens[i] is not (">" or ">>")) continue;

      var target = tokens[i + 1];
      if (target.StartsWith('&')) continue;
      AddIfFile(target, targets);
    }
  }

  /// <summary>Alvos de comandos que escrevem por si (<c>tee</c>, <c>cp</c>, <c>mv</c>,
  /// <c>sed -i</c>).</summary>
  private static void CollectCommandTargets(List<string> tokens, List<string> targets)
  {
    var command = FirstCommandToken(tokens);
    if (command is null) return;

    var name = Path.GetFileName(command).ToLowerInvariant();

    if (name == "tee")
    {
      foreach (var arg in FreeArguments(tokens, skipFrom: command)) AddIfFile(arg, targets);
      return;
    }

    if (LastArgIsDestination.Contains(name))
    {
      var args = FreeArguments(tokens, skipFrom: command);
      if (args.Count >= 2) AddIfFile(args[^1], targets);
      return;
    }

    if (name == "sed" && HasInPlaceFlag(tokens))
    {
      var args = SedOperands(tokens);
      foreach (var arg in args) AddIfFile(arg, targets);
    }
  }

  /// <summary>Primeiro token que e de fato o comando: pula redirecionamentos que venham
  /// antes e atribuicoes de variavel do tipo <c>VAR=valor cmd</c>.</summary>
  private static string? FirstCommandToken(List<string> tokens)
  {
    for (var i = 0; i < tokens.Count; i++)
    {
      var token = tokens[i];
      if (token is ">" or ">>")
      {
        i++;
        continue;
      }
      if (token.Length == 0) continue;
      if (token.Contains('=', StringComparison.Ordinal) && !token.StartsWith('-')) continue;
      if (token is "sudo" or "command" or "env" or "time" or "nohup") continue;
      return token;
    }
    return null;
  }

  /// <summary>Argumentos que nao sao flag nem alvo de redirecionamento, depois do comando.</summary>
  private static List<string> FreeArguments(List<string> tokens, string skipFrom)
  {
    var args = new List<string>();
    var started = false;

    for (var i = 0; i < tokens.Count; i++)
    {
      var token = tokens[i];

      if (token is ">" or ">>")
      {
        i++;
        continue;
      }
      if (!started)
      {
        if (token == skipFrom) started = true;
        continue;
      }
      if (token.StartsWith('-')) continue;
      args.Add(token);
    }

    return args;
  }

  private static bool HasInPlaceFlag(List<string> tokens)
    => tokens.Any(t => t.StartsWith("-i", StringComparison.Ordinal)
      || (t.StartsWith('-') && !t.StartsWith("--", StringComparison.Ordinal) && t.Contains('i', StringComparison.Ordinal)));

  /// <summary>
  /// Arquivos de um <c>sed -i</c>: tudo que sobra depois de descartar as flags e o script.
  /// O script vem depois de <c>-e</c>, quando ha, senao e o primeiro operando livre.
  /// </summary>
  private static List<string> SedOperands(List<string> tokens)
  {
    var operands = new List<string>();
    var scriptConsumed = false;
    var started = false;

    for (var i = 0; i < tokens.Count; i++)
    {
      var token = tokens[i];

      if (token is ">" or ">>")
      {
        i++;
        continue;
      }
      if (!started)
      {
        if (Path.GetFileName(token).Equals("sed", StringComparison.OrdinalIgnoreCase)) started = true;
        continue;
      }
      if (token is "-e" or "-f" or "--expression" or "--file")
      {
        i++;
        scriptConsumed = true;
        continue;
      }
      if (token.StartsWith('-')) continue;
      if (!scriptConsumed)
      {
        scriptConsumed = true;
        continue;
      }
      operands.Add(token);
    }

    return operands;
  }

  private static void AddIfFile(string candidate, List<string> targets)
  {
    var value = candidate.Trim();
    if (value.Length == 0) return;
    if (NullSinks.Contains(value, StringComparer.OrdinalIgnoreCase)) return;
    if (value is ">" or ">>" or "|" or "&") return;
    targets.Add(value);
  }
}
