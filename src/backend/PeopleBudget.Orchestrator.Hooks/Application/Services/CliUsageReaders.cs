using System.Text;
using System.Text.Json;

namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>
/// Le o consumo de uma sessao de QUALQUER uma das quatro CLIs do harness a partir do arquivo que a
/// propria CLI grava em disco, reconhecendo o formato pelo conteudo:
/// <list type="bullet">
/// <item>Claude Code: transcript JSONL (<see cref="TranscriptUsageReader"/>).</item>
/// <item>Codex: rollout JSONL em <c>~/.codex/sessions</c> (<see cref="CodexRolloutUsageReader"/>).</item>
/// <item>Gemini CLI: gravacao do chat em <c>~/.gemini/tmp/&lt;projeto&gt;/chats</c> (<see cref="GeminiChatUsageReader"/>).</item>
/// <item>Copilot CLI: <c>~/.copilot/session-state/&lt;sessao&gt;/events.jsonl</c> (<see cref="CopilotEventsUsageReader"/>).</item>
/// </list>
///
/// <para>Ate aqui so o Claude Code era lido; as outras tres iam ao Portal com zero tokens, que a
/// tela mostrava como se a sessao nao tivesse gasto nada.</para>
/// </summary>
public static class CliTranscriptReader
{
  /// <summary>
  /// Le o arquivo e devolve o consumo. Nulo quando o arquivo nao existe ou nao pode ser lido: o
  /// chamador nao envia nada, para nao apagar com zero um acumulado bom ja gravado.
  /// </summary>
  /// <param name="path">Arquivo da sessao.</param>
  /// <param name="skipSidechain">Ignora linhas de subagente (so no transcript do Claude Code).</param>
  public static TranscriptUsage? ReadFile(string? path, bool skipSidechain)
  {
    if (string.IsNullOrWhiteSpace(path)) return null;

    try
    {
      if (!File.Exists(path)) return null;

      string content;
      using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
      using (var reader = new StreamReader(stream, Encoding.UTF8))
        content = reader.ReadToEnd();

      return Parse(content, skipSidechain, path.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>Consolida o conteudo, escolhendo o leitor pelo formato.</summary>
  /// <param name="content">Conteudo do arquivo.</param>
  /// <param name="skipSidechain">Ignora linhas de subagente (Claude Code).</param>
  /// <param name="isJsonDocument">O arquivo e um JSON unico (gravacao antiga do Gemini).</param>
  public static TranscriptUsage Parse(string content, bool skipSidechain = false, bool isJsonDocument = false)
  {
    if (isJsonDocument) return GeminiChatUsageReader.Parse(content);

    var lines = content.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
    return Detect(lines) switch
    {
      ECliTranscriptFormat.Codex => CodexRolloutUsageReader.Parse(lines),
      ECliTranscriptFormat.Gemini => GeminiChatUsageReader.Parse(content),
      ECliTranscriptFormat.Copilot => CopilotEventsUsageReader.Parse(lines),
      _ => TranscriptUsageReader.Parse(lines, skipSidechain),
    };
  }

  /// <summary>Formato do arquivo pela primeira linha JSON reconhecivel.</summary>
  /// <param name="lines">Linhas do arquivo.</param>
  public static ECliTranscriptFormat Detect(IEnumerable<string> lines)
  {
    foreach (var raw in lines)
    {
      if (string.IsNullOrWhiteSpace(raw)) continue;
      try
      {
        using var document = JsonDocument.Parse(raw);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) continue;

        var type = TranscriptUsageReader.Text(root, "type");
        if (type == "session_meta" || (type is not null && root.TryGetProperty("payload", out _)))
          return ECliTranscriptFormat.Codex;
        if (root.TryGetProperty("projectHash", out _) || root.TryGetProperty("$set", out _)
            || root.TryGetProperty("messages", out _))
          return ECliTranscriptFormat.Gemini;
        if (type is not null && type.Contains('.', StringComparison.Ordinal) && root.TryGetProperty("data", out _))
          return ECliTranscriptFormat.Copilot;
        return ECliTranscriptFormat.Claude;
      }
      catch (JsonException)
      {
        if (raw.TrimStart().StartsWith('{') && raw.Contains("\"messages\"", StringComparison.Ordinal))
          return ECliTranscriptFormat.Gemini;
      }
    }
    return ECliTranscriptFormat.Claude;
  }

  /// <summary>Monta o consumo final a partir dos acumuladores.</summary>
  internal static TranscriptUsage Build(
    long input, long output, long cacheRead, long cacheWrite, int turns,
    IReadOnlyDictionary<string, int> tools, DateTimeOffset? first, DateTimeOffset? last,
    string source, long? apiDurationMs, bool measured)
    => new(
      Math.Max(0, input), Math.Max(0, output), Math.Max(0, cacheRead), Math.Max(0, cacheWrite),
      turns, tools, first, last, source, apiDurationMs, measured);

  /// <summary>Atualiza o intervalo observado.</summary>
  internal static void Track(DateTimeOffset? ts, ref DateTimeOffset? first, ref DateTimeOffset? last)
  {
    if (ts is not { } value) return;
    if (first is null || value < first) first = value;
    if (last is null || value > last) last = value;
  }

  /// <summary>Soma uma chamada de ferramenta.</summary>
  internal static void CountTool(Dictionary<string, int> tools, string? name)
  {
    if (string.IsNullOrWhiteSpace(name)) return;
    tools[name] = tools.TryGetValue(name, out var count) ? count + 1 : 1;
  }

  /// <summary>Parse tolerante de uma linha; nulo quando nao e um objeto JSON.</summary>
  internal static JsonDocument? TryParse(string raw)
  {
    if (string.IsNullOrWhiteSpace(raw)) return null;
    try
    {
      var document = JsonDocument.Parse(raw);
      if (document.RootElement.ValueKind == JsonValueKind.Object) return document;
      document.Dispose();
      return null;
    }
    catch (JsonException)
    {
      return null;
    }
  }

  /// <summary>Objeto filho, ou nulo.</summary>
  internal static JsonElement? Child(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.Object
      ? value
      : null;

  /// <summary>Numero que pode nao existir; nulo quando ausente.</summary>
  internal static long? OptionalNumber(JsonElement element, string property)
    => element.ValueKind == JsonValueKind.Object
       && element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.Number
       && value.TryGetDouble(out var number)
      ? (long)Math.Round(number)
      : null;
}

/// <summary>Formato do arquivo de sessao de cada CLI.</summary>
public enum ECliTranscriptFormat
{
  /// <summary>Transcript JSONL do Claude Code.</summary>
  Claude,

  /// <summary>Rollout JSONL do Codex.</summary>
  Codex,

  /// <summary>Gravacao do chat do Gemini CLI (JSON ou JSONL).</summary>
  Gemini,

  /// <summary>events.jsonl do Copilot CLI.</summary>
  Copilot,
}

/// <summary>
/// Consumo do rollout do Codex (<c>~/.codex/sessions/AAAA/MM/DD/rollout-...-&lt;sessao&gt;.jsonl</c>).
///
/// <para>O Codex grava um evento <c>event_msg</c> do tipo <c>token_count</c> a cada resposta do
/// modelo, com <c>info.total_token_usage</c> ja ACUMULADO da sessao. Vale o ultimo: somar os
/// eventos contaria a sessao varias vezes. No padrao OpenAI a entrada inclui os tokens de cache;
/// aqui ela e separada para a soma dos quatro contadores bater com <c>total_tokens</c>.</para>
/// </summary>
public static class CodexRolloutUsageReader
{
  /// <summary>Fonte gravada na etapa.</summary>
  public const string Source = "codex-rollout";

  /// <summary>Consolida as linhas do rollout.</summary>
  /// <param name="lines">Linhas JSONL.</param>
  public static TranscriptUsage Parse(IEnumerable<string> lines)
  {
    long[]? total = null;
    var tools = new Dictionary<string, int>(StringComparer.Ordinal);
    var responses = new HashSet<string>(StringComparer.Ordinal);
    var tokenEvents = 0;
    DateTimeOffset? first = null;
    DateTimeOffset? last = null;

    foreach (var raw in lines)
    {
      using var document = CliTranscriptReader.TryParse(raw);
      if (document is null) continue;
      var root = document.RootElement;
      CliTranscriptReader.Track(TranscriptUsageReader.Timestamp(root), ref first, ref last);

      var type = TranscriptUsageReader.Text(root, "type");
      if (CliTranscriptReader.Child(root, "payload") is not { } payload) continue;
      var payloadType = TranscriptUsageReader.Text(payload, "type");

      if (type == "event_msg" && payloadType == "token_count"
          && CliTranscriptReader.Child(payload, "info") is { } info
          && CliTranscriptReader.Child(info, "total_token_usage") is { } usage)
      {
        tokenEvents++;
        var input = TranscriptUsageReader.Number(usage, "input_tokens");
        var cached = TranscriptUsageReader.Number(usage, "cached_input_tokens");
        var cacheWrite = TranscriptUsageReader.Number(usage, "cache_write_input_tokens");
        total = [input - cached - cacheWrite, TranscriptUsageReader.Number(usage, "output_tokens"), cached, cacheWrite];
      }
      else if (type == "token_usage_record" && TranscriptUsageReader.Text(payload, "response_id") is { } responseId)
      {
        responses.Add(responseId);
      }
      else if (type == "response_item" && payloadType is "function_call" or "custom_tool_call" or "local_shell_call" or "web_search_call")
      {
        CliTranscriptReader.CountTool(tools, TranscriptUsageReader.Text(payload, "name") ?? payloadType);
      }
    }

    var turns = responses.Count > 0 ? responses.Count : tokenEvents;
    return total is null
      ? CliTranscriptReader.Build(0, 0, 0, 0, 0, tools, first, last, Source, null, measured: false)
      : CliTranscriptReader.Build(total[0], total[1], total[2], total[3], turns, tools, first, last, Source, null, measured: true);
  }
}

/// <summary>
/// Consumo da gravacao do chat do Gemini CLI (<c>~/.gemini/tmp/&lt;projeto&gt;/chats/session-*.jsonl</c>,
/// ou <c>.json</c> nas versoes antigas).
///
/// <para>Cada mensagem do modelo (<c>type=gemini</c>) traz <c>tokens</c> com <c>input</c> (inclui o
/// cache), <c>output</c>, <c>cached</c>, <c>thoughts</c>, <c>tool</c> e <c>total</c>. No JSONL a
/// mesma mensagem pode reaparecer atualizada (linhas <c>$set</c>), por isso vale a ultima versao
/// de cada <c>id</c>. Raciocinio conta como saida, que e como o provedor cobra.</para>
/// </summary>
public static class GeminiChatUsageReader
{
  /// <summary>Fonte gravada na etapa.</summary>
  public const string Source = "gemini-chat";

  /// <summary>Consolida o conteudo (JSON unico ou JSONL).</summary>
  /// <param name="content">Conteudo do arquivo.</param>
  public static TranscriptUsage Parse(string content)
  {
    var messages = new Dictionary<string, string>(StringComparer.Ordinal);
    var anonymous = 0;
    DateTimeOffset? first = null;
    DateTimeOffset? last = null;

    void Collect(JsonElement message)
    {
      if (message.ValueKind != JsonValueKind.Object) return;
      var id = TranscriptUsageReader.Text(message, "id") ?? $"anon-{anonymous++}";
      messages[id] = message.GetRawText();
    }

    void Visit(JsonElement root)
    {
      if (TranscriptUsageReader.Text(root, "startTime") is { } start
          && DateTimeOffset.TryParse(start, out var started))
        CliTranscriptReader.Track(started.ToUniversalTime(), ref first, ref last);

      if (root.TryGetProperty("messages", out var list) && list.ValueKind == JsonValueKind.Array)
        foreach (var message in list.EnumerateArray()) Collect(message);

      if (CliTranscriptReader.Child(root, "$set") is { } set
          && set.TryGetProperty("messages", out var setList) && setList.ValueKind == JsonValueKind.Array)
        foreach (var message in setList.EnumerateArray()) Collect(message);

      if (TranscriptUsageReader.Text(root, "type") is not null && root.TryGetProperty("id", out _))
        Collect(root);
    }

    using (var whole = CliTranscriptReader.TryParse(content.Trim()))
    {
      if (whole is not null)
      {
        Visit(whole.RootElement);
      }
      else
      {
        foreach (var raw in content.Split('\n'))
        {
          using var document = CliTranscriptReader.TryParse(raw.TrimEnd('\r'));
          if (document is not null) Visit(document.RootElement);
        }
      }
    }

    long input = 0, output = 0, cacheRead = 0;
    var turns = 0;
    var tools = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var raw in messages.Values)
    {
      using var document = JsonDocument.Parse(raw);
      var message = document.RootElement;
      CliTranscriptReader.Track(TranscriptUsageReader.Timestamp(message), ref first, ref last);
      if (TranscriptUsageReader.Text(message, "type") != "gemini") continue;

      if (message.TryGetProperty("toolCalls", out var calls) && calls.ValueKind == JsonValueKind.Array)
        foreach (var call in calls.EnumerateArray())
          CliTranscriptReader.CountTool(tools, call.ValueKind == JsonValueKind.Object ? TranscriptUsageReader.Text(call, "name") : null);

      if (CliTranscriptReader.Child(message, "tokens") is not { } tokens) continue;
      turns++;
      var cached = TranscriptUsageReader.Number(tokens, "cached");
      input += Math.Max(0, TranscriptUsageReader.Number(tokens, "input") - cached) + TranscriptUsageReader.Number(tokens, "tool");
      output += TranscriptUsageReader.Number(tokens, "output") + TranscriptUsageReader.Number(tokens, "thoughts");
      cacheRead += cached;
    }

    return CliTranscriptReader.Build(input, output, cacheRead, 0, turns, tools, first, last, Source, null, measured: turns > 0);
  }
}

/// <summary>
/// Consumo do <c>events.jsonl</c> do Copilot CLI (<c>~/.copilot/session-state/&lt;sessao&gt;/</c>).
///
/// <para>Tres fontes, todas reais, de versoes diferentes da CLI:</para>
/// <list type="bullet">
/// <item><c>session.usage_checkpoint</c>: <c>accountingSnapshot.modelMetrics</c> ACUMULADO da sessao,
/// gravado a cada chamada nas versoes 1.0.10x.</item>
/// <item><c>session.usage_record</c>: uma linha por chamada ao modelo, somada sem repetir o
/// <c>usageId</c>.</item>
/// <item><c>session.shutdown</c>: <c>modelMetrics</c> do trecho da sessao, gravado so no
/// encerramento (versoes antigas, e a unica fonte delas).</item>
/// </list>
/// <para>Cada uma e um piso do consumo real (o checkpoint pode estar uma chamada atras; os
/// registros nao existem nas versoes antigas; o encerramento so cobre trechos fechados), entao
/// vale a MAIOR. Nos tres, <c>inputTokens</c> ja inclui o cache lido e gravado; aqui ele e
/// separado. Custo em dolar o Copilot nao informa (cobra por premium request).</para>
/// </summary>
public static class CopilotEventsUsageReader
{
  /// <summary>Fonte gravada na etapa.</summary>
  public const string Source = "copilot-session-state";

  /// <summary>Consolida as linhas do events.jsonl.</summary>
  /// <param name="lines">Linhas JSONL.</param>
  public static TranscriptUsage Parse(IEnumerable<string> lines)
  {
    Tally? checkpoint = null;
    var records = new Tally();
    var recordIds = new HashSet<string>(StringComparer.Ordinal);
    var shutdowns = new Tally();
    var tools = new Dictionary<string, int>(StringComparer.Ordinal);
    DateTimeOffset? first = null;
    DateTimeOffset? last = null;

    foreach (var raw in lines)
    {
      using var document = CliTranscriptReader.TryParse(raw);
      if (document is null) continue;
      var root = document.RootElement;
      CliTranscriptReader.Track(TranscriptUsageReader.Timestamp(root), ref first, ref last);

      if (CliTranscriptReader.Child(root, "data") is not { } data) continue;
      switch (TranscriptUsageReader.Text(root, "type"))
      {
        case "session.usage_checkpoint":
          if (CliTranscriptReader.Child(data, "accountingSnapshot") is { } snapshot)
          {
            var tally = new Tally();
            tally.AddMetrics(snapshot);
            tally.ApiDurationMs = CliTranscriptReader.OptionalNumber(snapshot, "totalApiDurationMs");
            checkpoint = tally;
          }
          break;

        case "session.usage_record":
          if (CliTranscriptReader.Child(data, "usage") is { } usage)
          {
            var key = (CliTranscriptReader.Child(usage, "accounting") is { } accounting
                ? TranscriptUsageReader.Text(accounting, "usageId") : null)
              ?? TranscriptUsageReader.Text(usage, "apiCallId")
              ?? TranscriptUsageReader.Text(root, "id")
              ?? Guid.NewGuid().ToString("N");
            if (!recordIds.Add(key)) break;
            records.Add(usage, requests: 1);
            records.ApiDurationMs = (records.ApiDurationMs ?? 0) + (CliTranscriptReader.OptionalNumber(usage, "duration") ?? 0);
          }
          break;

        case "session.shutdown":
          var segment = new Tally();
          if (!segment.AddMetrics(data) && CliTranscriptReader.Child(data, "accountingSnapshot") is { } closing)
            segment.AddMetrics(closing);
          var segmentApi = CliTranscriptReader.OptionalNumber(data, "totalApiDurationMs")
            ?? (CliTranscriptReader.Child(data, "accountingSnapshot") is { } s2 ? CliTranscriptReader.OptionalNumber(s2, "totalApiDurationMs") : null);
          shutdowns.Merge(segment);
          if (segmentApi is { } api) shutdowns.ApiDurationMs = (shutdowns.ApiDurationMs ?? 0) + api;
          break;

        case "tool.execution_start":
          CliTranscriptReader.CountTool(tools, TranscriptUsageReader.Text(data, "toolName"));
          break;
      }
    }

    var best = new[] { checkpoint, records, shutdowns }
      .Where(t => t is { Seen: true })
      .OrderByDescending(t => t!.Total)
      .FirstOrDefault();

    return best is null
      ? CliTranscriptReader.Build(0, 0, 0, 0, 0, tools, first, last, Source, null, measured: false)
      : CliTranscriptReader.Build(
        best.Input - best.CacheRead - best.CacheWrite, best.Output, best.CacheRead, best.CacheWrite,
        best.Requests, tools, first, last, Source, best.ApiDurationMs, measured: true);
  }

  /// <summary>Acumulador de uma das fontes.</summary>
  private sealed class Tally
  {
    public long Input;
    public long Output;
    public long CacheRead;
    public long CacheWrite;
    public int Requests;
    public bool Seen;
    public long? ApiDurationMs;

    public long Total => Input + Output;

    /// <summary>Soma um bloco <c>usage</c> (inputTokens inclui o cache).</summary>
    public void Add(JsonElement usage, int requests)
    {
      Seen = true;
      Input += TranscriptUsageReader.Number(usage, "inputTokens");
      Output += TranscriptUsageReader.Number(usage, "outputTokens");
      CacheRead += TranscriptUsageReader.Number(usage, "cacheReadTokens");
      CacheWrite += TranscriptUsageReader.Number(usage, "cacheWriteTokens");
      Requests += requests;
    }

    /// <summary>Soma <c>modelMetrics</c> de todos os modelos; falso quando nao ha o bloco.</summary>
    public bool AddMetrics(JsonElement container)
    {
      if (CliTranscriptReader.Child(container, "modelMetrics") is not { } metrics) return false;
      foreach (var model in metrics.EnumerateObject())
      {
        if (CliTranscriptReader.Child(model.Value, "usage") is not { } usage) continue;
        var requests = CliTranscriptReader.Child(model.Value, "requests") is { } r
          ? (int)(CliTranscriptReader.OptionalNumber(r, "count") ?? 0)
          : 0;
        Add(usage, requests);
      }
      return true;
    }

    /// <summary>Junta outro trecho.</summary>
    public void Merge(Tally other)
    {
      if (!other.Seen) return;
      Seen = true;
      Input += other.Input;
      Output += other.Output;
      CacheRead += other.CacheRead;
      CacheWrite += other.CacheWrite;
      Requests += other.Requests;
    }
  }
}
