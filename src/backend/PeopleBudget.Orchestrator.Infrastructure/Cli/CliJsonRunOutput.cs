using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Le a saida estruturada que a CLI devolve na rota one-shot (RIC-227, Frente 5 / RIC-65): o
/// texto da resposta e o consumo REAL.
///
/// <para>Ate aqui tokens e custo eram estimados por tamanho de string
/// (<c>(prompt + saida) / 4</c>), o que ignora justamente o que domina a conta: os tokens de
/// cache. Uma chamada trivial medida em 05/08 reportou 2 tokens de entrada e 4 de saida — e
/// 44.080 de cache. A estimativa erra por ordens de grandeza, sempre para baixo.</para>
///
/// <para><b>Streaming desde a RIC-271.</b> A saida passou de um envelope unico no fim
/// (<c>--output-format json</c>) para uma linha JSON por evento (<c>stream-json</c>). O envelope
/// so chegava quando o processo terminava, entao nao havia como saber quantas voltas o agente ja
/// tinha dado enquanto ele rodava — e um step de 103 voltas so era percebido depois de pago. Com
/// eventos, o <see cref="CliTurnCounter"/> conta as voltas ao vivo. O evento final
/// (<c>"type":"result"</c>) do claude traz os mesmos campos do envelope antigo; o do gemini traz
/// <c>stats</c>, e com ele o gemini passa a ter consumo MEDIDO pela primeira vez.</para>
///
/// <para>Tolerante por decisao: qualquer saida que nao seja reconhecida volta como texto cru,
/// sem consumo medido. Uma CLI que mude de formato nao pode derrubar a execucao — no pior caso o
/// chamador volta a estimar. O envelope unico antigo continua sendo lido.</para>
/// </summary>
public static class CliJsonRunOutput
{
  /// <summary>
  /// Ferramentas que emitem saida estruturada na rota one-shot. Validado com amostra real:
  /// claude (<c>stream-json</c>) e gemini (<c>stream-json</c>) em 23/09/2026; copilot 1.0.104
  /// (<c>--output-format json</c>, JSONL) em 29/10/2026, inclusive com <c>--silent</c> e com
  /// sessao retomada; codex 0.57 (<c>exec --json</c>, JSONL) em 29/10/2026 — a amostra local
  /// falhou por modelo nao suportado na conta, mas confirmou o envelope de eventos
  /// (<c>thread.started</c>, <c>turn.*</c>, <c>item.*</c>, <c>error</c>); o consumo segue o
  /// formato documentado de <c>turn.completed</c>.
  /// </summary>
  public static bool EmitsJson(string cliTool)
    => cliTool.ToLowerInvariant() is "claude" or "gemini" or "codex" or "copilot" or "kiro";

  /// <summary>
  /// Argumentos que pedem a saida em eventos. O claude exige <c>--verbose</c> junto com
  /// <c>stream-json</c> no modo <c>--print</c>; sem ele recusa o formato. O <c>--json</c> do codex
  /// e opcao do subcomando <c>exec</c> e precisa vir depois dele.
  /// </summary>
  public static string[] FormatArgs(string cliTool)
    => cliTool.ToLowerInvariant() switch
    {
      "claude" => ["--output-format", "stream-json", "--verbose"],
      "gemini" => ["--output-format", "stream-json"],
      "copilot" => ["--output-format", "json"],
      "codex" => ["--json"],
      "kiro" => ["--output-format", "stream-json"],
      _ => [],
    };

  /// <summary>
  /// Extrai texto e consumo da saida. Sem evento ou envelope reconhecivel, devolve o texto
  /// recebido e consumo nulo.
  /// </summary>
  /// <param name="raw">Saida acumulada do processo.</param>
  public static (string Text, CliUsage? Usage) Parse(string raw)
  {
    var parsed = ParseRun(raw);
    return (parsed.Text, parsed.Usage);
  }

  /// <summary>
  /// Igual ao <see cref="Parse"/>, dizendo tambem se o consumo e o ACUMULADO da sessao. O
  /// copilot so reporta o total da sessao (<c>session.usage_checkpoint</c>): numa sessao retomada
  /// ele soma as invocacoes anteriores, e quem chama precisa descontar o que ja foi contado.
  /// </summary>
  /// <param name="raw">Saida acumulada do processo.</param>
  public static CliJsonRunParse ParseRun(string raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
      return new(raw, null);

    var objects = JsonObjects(Unwrap(raw));
    if (objects.Count == 0)
      return new(raw, null);

    try
    {
      if (ParseEnvelope(objects) is { } envelope)
        return new(envelope.Text, envelope.Usage);

      var events = ReadEvents(objects);
      try
      {
        return KiroRunOutput.Parse(events)?.AsCommonResult()
          ?? ParseCopilotStream(events)
          ?? ParseCodexStream(events)
          ?? (ParseGeminiStream(objects) is { } gemini ? new(gemini.Text, gemini.Usage) : new(raw, null));
      }
      finally
      {
        foreach (var document in events)
          document.Dispose();
      }
    }
    catch (JsonException)
    {
      return new(raw, null);
    }
  }

  /// <summary>
  /// Eventos legiveis com <c>type</c> textual na raiz. Os ilegiveis ficam de fora, pelo mesmo
  /// motivo do <see cref="TryParse"/>.
  /// </summary>
  private static List<JsonDocument> ReadEvents(IReadOnlyList<string> objects)
  {
    var events = new List<JsonDocument>(objects.Count);
    foreach (var candidate in objects)
    {
      var document = TryParse(candidate);
      if (document is null)
        continue;
      if (EventType(document.RootElement) is null)
      {
        document.Dispose();
        continue;
      }
      events.Add(document);
    }
    return events;
  }

  private static string? EventType(JsonElement root)
    => root.ValueKind == JsonValueKind.Object
       && root.TryGetProperty("type", out var type)
       && type.ValueKind == JsonValueKind.String
      ? type.GetString()
      : null;

  private static string? Text(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.String
      ? value.GetString()
      : null;

  private static JsonElement? Child(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.Object
      ? value
      : null;

  /// <summary>
  /// JSONL do copilot (<c>--output-format json</c>). Reconhecido por eventos <c>session.*</c> ou
  /// <c>assistant.*</c>, que nenhuma outra CLI emite.
  ///
  /// <para><b>Texto</b>: o <c>content</c> do ultimo <c>assistant.message</c> de
  /// <c>phase</c> <c>final_answer</c>; sem ele, o ultimo <c>assistant.message</c> com conteudo
  /// (os que so pedem ferramenta vem com <c>content</c> vazio). Formato reconhecido sem texto
  /// devolve vazio, nunca o JSONL cru.</para>
  ///
  /// <para><b>Consumo</b>: o ULTIMO <c>session.usage_checkpoint</c>, em
  /// <c>data.accountingSnapshot.modelMetrics</c>, somando os modelos. E o total da SESSAO, nao da
  /// invocacao (medido em 29/10/2026: a segunda invocacao de uma sessao retomada reportou
  /// <c>requests.count</c> 2). Sem checkpoint, vale o <c>session.shutdown</c> (tambem total da
  /// sessao) e, por ultimo, os <c>session.usage_record</c>, um por chamada, somados sem repetir o
  /// <c>usageId</c> — esses sao da invocacao.</para>
  /// </summary>
  private static CliJsonRunParse? ParseCopilotStream(IReadOnlyList<JsonDocument> events)
  {
    var recognized = false;
    string? finalAnswer = null;
    string? lastAnswer = null;
    JsonElement? checkpoint = null;
    JsonElement? shutdown = null;
    long? resultApiDuration = null;
    var records = new List<JsonElement>();
    var recordIds = new HashSet<string>(StringComparer.Ordinal);

    foreach (var document in events)
    {
      var root = document.RootElement;
      var kind = EventType(root)!;
      if (kind.StartsWith("session.", StringComparison.Ordinal)
          || kind.StartsWith("assistant.", StringComparison.Ordinal))
        recognized = true;

      var data = Child(root, "data");

      switch (kind)
      {
        case "assistant.message" when data is { } message:
          var content = Text(message, "content");
          if (string.IsNullOrEmpty(content))
            break;
          lastAnswer = content;
          if (Text(message, "phase") == "final_answer")
            finalAnswer = content;
          break;

        case "session.usage_checkpoint" when data is { } snapshot
                                           && Child(snapshot, "accountingSnapshot") is { } accounting
                                           && Child(accounting, "modelMetrics") is not null:
          checkpoint = accounting;
          break;

        case "session.shutdown" when data is { } closing:
          if (Child(closing, "modelMetrics") is not null)
            shutdown = closing;
          else if (Child(closing, "accountingSnapshot") is { } closingAccounting
                   && Child(closingAccounting, "modelMetrics") is not null)
            shutdown = closingAccounting;
          break;

        case "session.usage_record" when data is { } record && Child(record, "usage") is { } recordUsage:
          var usageId = Child(recordUsage, "accounting") is { } recordAccounting
            ? Text(recordAccounting, "usageId")
            : null;
          if (usageId is null || recordIds.Add(usageId))
            records.Add(recordUsage);
          break;

        case "result" when Child(root, "usage") is { } resultUsage:
          resultApiDuration = Optional(resultUsage, "totalApiDurationMs");
          break;
      }
    }

    if (!recognized)
      return null;

    var text = finalAnswer ?? lastAnswer ?? string.Empty;

    if ((checkpoint ?? shutdown) is { } total)
      return new(text, ReadCopilotModelMetrics(total, resultApiDuration), UsageIsSessionTotal: true);

    if (records.Count > 0)
      return new(text, ReadCopilotRecords(records, resultApiDuration));

    return new(text, null);
  }

  /// <summary>
  /// Soma os modelos de <c>modelMetrics</c>. O <c>inputTokens</c> do copilot JA inclui o cache
  /// (amostra: 14.635 = 3 + 0 de leitura + 14.632 de gravacao), entao a entrada nao cacheada e o
  /// que sobra. Voltas sao as chamadas ao modelo (<c>requests.count</c>). Custo em dolar o copilot
  /// nao reporta — ele cobra em requisicoes premium —, entao vai zero.
  /// </summary>
  private static CliUsage ReadCopilotModelMetrics(JsonElement owner, long? resultApiDuration)
  {
    long input = 0, output = 0, cacheRead = 0, cacheWrite = 0;
    int? turns = null;

    foreach (var model in owner.GetProperty("modelMetrics").EnumerateObject())
    {
      if (Child(model.Value, "usage") is { } usage)
      {
        var cachedRead = Number(usage, "cacheReadTokens");
        var cachedWrite = Number(usage, "cacheWriteTokens");
        input += Math.Max(0, Number(usage, "inputTokens") - cachedRead - cachedWrite);
        output += Number(usage, "outputTokens");
        cacheRead += cachedRead;
        cacheWrite += cachedWrite;
      }

      if (Child(model.Value, "requests") is { } requests && Optional(requests, "count") is { } count)
        turns = (turns ?? 0) + (int)count;
    }

    return new CliUsage(
      input, output, cacheRead, cacheWrite, 0m, turns,
      Optional(owner, "totalApiDurationMs") ?? resultApiDuration);
  }

  private static CliUsage ReadCopilotRecords(IReadOnlyList<JsonElement> records, long? resultApiDuration)
  {
    long input = 0, output = 0, cacheRead = 0, cacheWrite = 0;
    foreach (var usage in records)
    {
      var cachedRead = Number(usage, "cacheReadTokens");
      var cachedWrite = Number(usage, "cacheWriteTokens");
      input += Math.Max(0, Number(usage, "inputTokens") - cachedRead - cachedWrite);
      output += Number(usage, "outputTokens");
      cacheRead += cachedRead;
      cacheWrite += cachedWrite;
    }

    return new CliUsage(input, output, cacheRead, cacheWrite, 0m, records.Count, resultApiDuration);
  }

  /// <summary>
  /// JSONL do <c>codex exec --json</c>. Reconhecido por <c>thread.started</c>, <c>turn.*</c> ou
  /// <c>item.*</c>.
  ///
  /// <para><b>Texto</b>: o <c>text</c> do ultimo <c>item.completed</c> cujo item e
  /// <c>agent_message</c>. Sem resposta e com falha (<c>turn.failed</c> ou <c>error</c>), volta a
  /// mensagem de erro, para o motivo chegar ao Portal; sem nenhum dos dois, vazio.</para>
  ///
  /// <para><b>Consumo</b>: soma dos <c>turn.completed</c>. <c>input_tokens</c> inclui o
  /// <c>cached_input_tokens</c>, entao a entrada nao cacheada e a diferenca. A saida e
  /// <c>output_tokens</c>, que no padrao OpenAI ja contem o <c>reasoning_output_tokens</c> — somar
  /// os dois contaria o raciocinio duas vezes. O codex nao reporta dolar nem tempo de API.</para>
  ///
  /// <para><b>Voltas</b>: o <c>turn.completed</c> do <c>exec</c> e um por invocacao e nao mede o
  /// loop agentico. Conta-se como no gemini: cada item de acao concluido (comando, edicao de
  /// arquivo, ferramenta MCP, busca na web) mais a resposta final.</para>
  /// </summary>
  private static CliJsonRunParse? ParseCodexStream(IReadOnlyList<JsonDocument> events)
  {
    var recognized = false;
    string? answer = null;
    string? failure = null;
    var completedTurns = 0;
    var actions = 0;
    long input = 0, cached = 0, output = 0;

    foreach (var document in events)
    {
      var root = document.RootElement;
      var kind = EventType(root)!;

      switch (kind)
      {
        case "thread.started" or "turn.started":
          recognized = true;
          break;

        case "turn.completed":
          recognized = true;
          completedTurns++;
          if (Child(root, "usage") is { } usage)
          {
            input += Number(usage, "input_tokens");
            cached += Number(usage, "cached_input_tokens");
            output += Number(usage, "output_tokens");
          }
          break;

        case "turn.failed":
          recognized = true;
          failure = (Child(root, "error") is { } error ? Text(error, "message") : null) ?? failure;
          break;

        case "error":
          failure = Text(root, "message") ?? failure;
          break;

        case "item.completed":
          recognized = true;
          if (Child(root, "item") is not { } item)
            break;
          switch (Text(item, "type"))
          {
            case "agent_message":
              answer = Text(item, "text") ?? answer;
              break;
            case "command_execution" or "file_change" or "mcp_tool_call" or "web_search":
              actions++;
              break;
          }
          break;

        default:
          if (kind.StartsWith("item.", StringComparison.Ordinal))
            recognized = true;
          break;
      }
    }

    if (!recognized)
      return null;

    var text = answer ?? failure ?? string.Empty;
    if (completedTurns == 0)
      return new(text, null);

    return new(text, new CliUsage(
      Math.Max(0, input - cached),
      output,
      cached,
      0,
      0m,
      actions + (answer is null ? 0 : 1)));
  }

  /// <summary>
  /// Envelope com <c>result</c>: o antigo, unico, ou o evento final do <c>stream-json</c> do
  /// claude, que tem os mesmos campos. Vale o ULTIMO, porque no streaming o resultado e o
  /// fechamento.
  /// </summary>
  private static (string Text, CliUsage? Usage)? ParseEnvelope(IReadOnlyList<string> objects)
  {
    for (var index = objects.Count - 1; index >= 0; index--)
    {
      if (!objects[index].Contains("\"result\"", StringComparison.Ordinal))
        continue;

      using var document = TryParse(objects[index]);
      if (document is null)
        continue;
      var root = document.RootElement;

      if (root.ValueKind != JsonValueKind.Object
          || !root.TryGetProperty("result", out var result)
          || result.ValueKind != JsonValueKind.String)
        continue;

      return (result.GetString() ?? string.Empty, ReadUsage(root));
    }

    return null;
  }

  /// <summary>
  /// Streaming do gemini: o texto vem em pedacos (<c>"delta":true</c>) nas mensagens do papel
  /// assistant, e o consumo no <c>stats</c> do evento final.
  /// </summary>
  private static (string Text, CliUsage? Usage)? ParseGeminiStream(IReadOnlyList<string> objects)
  {
    var text = new StringBuilder();
    CliUsage? usage = null;
    var recognized = false;

    foreach (var candidate in objects)
    {
      var isMessage = candidate.Contains("\"assistant\"", StringComparison.Ordinal);
      var isResult = candidate.Contains("\"stats\"", StringComparison.Ordinal);
      if (!isMessage && !isResult)
        continue;

      using var document = TryParse(candidate);
      if (document is null)
        continue;
      var root = document.RootElement;
      if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out var type))
        continue;

      var kind = type.GetString();

      if (kind == "message"
          && root.TryGetProperty("role", out var role) && role.GetString() == "assistant"
          && root.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
      {
        text.Append(content.GetString());
        recognized = true;
      }
      else if (kind == "result"
               && root.TryGetProperty("stats", out var stats) && stats.ValueKind == JsonValueKind.Object)
      {
        usage = ReadGeminiStats(stats);
        recognized = true;
      }
    }

    return recognized ? (text.ToString(), usage) : null;
  }

  /// <summary>
  /// Consumo do gemini. <c>input</c> e a entrada NAO cacheada e <c>cached</c> a cacheada. A saida
  /// e tirada como <c>total_tokens - input_tokens</c>, e nao de <c>output_tokens</c>: o total
  /// reportado inclui os tokens de raciocinio, que sao cobrados como saida e nao aparecem em
  /// <c>output_tokens</c>. Assim a soma bate com o <c>total_tokens</c> que a propria CLI informa.
  /// Custo em dolar o gemini nao reporta: vai zero, e quem estima e o chamador.
  /// </summary>
  private static CliUsage ReadGeminiStats(JsonElement stats)
  {
    var input = Number(stats, "input");
    var cached = Number(stats, "cached");
    var inputTotal = Number(stats, "input_tokens");
    var output = Optional(stats, "total_tokens") is { } total && total >= inputTotal
      ? total - inputTotal
      : Number(stats, "output_tokens");

    return new CliUsage(
      input,
      output,
      cached,
      0,
      0m,
      Optional(stats, "tool_calls") is { } calls ? (int)calls + 1 : null,
      Optional(stats, "duration_ms"));
  }

  private static CliUsage? ReadUsage(JsonElement root)
  {
    if (!root.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
      return null;

    var cost = root.TryGetProperty("total_cost_usd", out var costElement)
               && costElement.TryGetDecimal(out var parsedCost)
      ? parsedCost
      : 0m;

    return new CliUsage(
      Number(usage, "input_tokens"),
      Number(usage, "output_tokens"),
      Number(usage, "cache_read_input_tokens"),
      Number(usage, "cache_creation_input_tokens"),
      cost,
      Optional(root, "num_turns") is { } turns ? (int)turns : null,
      Optional(root, "duration_api_ms"));
  }

  private static long Number(JsonElement element, string property)
    => Optional(element, property) ?? 0;

  /// <summary>
  /// Numero que pode legitimamente NAO existir. Diferente de <see cref="Number"/>, que devolve
  /// zero: para voltas e tempo de API, zero seria uma medida — "o agente nao deu volta nenhuma" —
  /// e nao a ausencia dela. Sao campos do envelope da raiz, nao de <c>usage</c>, e nem toda CLI
  /// os emite.
  ///
  /// <para>A checagem de <see cref="JsonValueKind.Number"/> nao e redundante:
  /// <c>TryGetInt64</c> LANCA quando o elemento e de outro tipo — so devolve <c>false</c> para
  /// numero fora de faixa. E a excecao dele e <see cref="InvalidOperationException"/>, que
  /// atravessa o <c>catch (JsonException)</c> do <see cref="Parse"/> e derrubaria a execucao.
  /// Um campo com tipo inesperado no envelope da CLI e exatamente o caso que a tolerancia
  /// deste tipo existe para absorver.</para>
  /// </summary>
  private static long? Optional(JsonElement element, string property)
    => element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.Number
       && value.TryGetInt64(out var number)
      ? number
      : null;

  /// <summary>
  /// Um evento ilegivel nao invalida os outros: o PTY pode corromper so a linha longa de um
  /// evento intermediario, e o <c>result</c> continua legivel.
  /// </summary>
  private static JsonDocument? TryParse(string json)
  {
    try
    {
      return JsonDocument.Parse(json);
    }
    catch (JsonException)
    {
      return null;
    }
  }

  private static readonly Regex AnsiCsi = new(@"\x1B\[[0-?]*[ -/]*[@-~]", RegexOptions.Compiled);
  private static readonly Regex AnsiOsc = new(@"\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled);
  private static readonly Regex CtrlChars = new(@"[\x00-\x1F\x7F]", RegexOptions.Compiled);

  /// <summary>
  /// Tira as quebras de linha cruas e as sequencias de controle do terminal. Dentro de uma
  /// string JSON a quebra vem escapada (<c>\n</c>), entao a quebra crua so existe como separador
  /// de eventos — ou inserida pelo PTY ao reapresentar uma linha longa, o que partiria o objeto
  /// ao meio. O PTY (ConPTY no Windows) tambem intercala sequencias ANSI (posicao de cursor,
  /// limpeza de linha) quando a linha passa da largura do terminal: o evento com o documento
  /// inteiro do refinamento passa, o <c>JsonDocument.Parse</c> recusava e o JSON cru, com
  /// <c>\n</c> literais, chegava ao Portal. Sem elas, os objetos ficam colados e o recorte por
  /// chaves os separa de novo.
  /// </summary>
  private static string Unwrap(string raw)
    => CtrlChars.Replace(AnsiCsi.Replace(AnsiOsc.Replace(raw, string.Empty), string.Empty), string.Empty);

  /// <summary>
  /// Recorta todos os objetos JSON completos de nivel superior, na ordem. O primeiro nao chega
  /// sozinho: vem depois de qualquer ruido que a CLI tenha escrito antes (aviso de atualizacao,
  /// banner). Objeto sem fechamento — processo encerrado no meio — e descartado.
  /// </summary>
  private static IReadOnlyList<string> JsonObjects(string raw)
  {
    var objects = new List<string>();
    var start = -1;
    var depth = 0;
    var inString = false;
    var escaped = false;

    for (var index = 0; index < raw.Length; index++)
    {
      var character = raw[index];

      if (depth == 0)
      {
        if (character != '{') continue;
        start = index;
        depth = 1;
        inString = false;
        escaped = false;
        continue;
      }

      if (inString)
      {
        if (escaped) escaped = false;
        else if (character == '\\') escaped = true;
        else if (character == '"') inString = false;
        continue;
      }

      if (character == '"') inString = true;
      else if (character == '{') depth++;
      else if (character == '}' && --depth == 0)
        objects.Add(raw[start..(index + 1)]);
    }

    return objects;
  }
}

/// <summary>
/// Texto e consumo lidos da saida da CLI.
/// </summary>
/// <param name="Text">Resposta do agente; vazio quando o formato foi reconhecido sem resposta.</param>
/// <param name="Usage">Consumo medido, ou nulo quando nao reportado.</param>
/// <param name="UsageIsSessionTotal">
/// O consumo e o acumulado da sessao da CLI, e nao so desta invocacao (copilot). Quem retoma a
/// sessao precisa descontar o que as invocacoes anteriores ja reportaram.
/// </param>
public readonly record struct CliJsonRunParse(string Text, CliUsage? Usage, bool UsageIsSessionTotal = false);
