using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>
/// Consumo de uma sessao (ou de um subagente) lido do transcript JSONL da CLI.
/// </summary>
/// <param name="InputTokens">Soma de <c>usage.input_tokens</c>.</param>
/// <param name="OutputTokens">Soma de <c>usage.output_tokens</c>.</param>
/// <param name="CacheReadTokens">Soma de <c>usage.cache_read_input_tokens</c>.</param>
/// <param name="CacheCreationTokens">Soma de <c>usage.cache_creation_input_tokens</c>.</param>
/// <param name="Turns">Mensagens do assistente distintas (voltas do loop agentico).</param>
/// <param name="ToolCounts">Chamadas de ferramenta por nome.</param>
/// <param name="FirstTimestamp">Primeiro instante registrado no transcript.</param>
/// <param name="LastTimestamp">Ultimo instante registrado no transcript.</param>
/// <param name="Source">Formato lido: <c>claude-transcript</c>, <c>codex-rollout</c>, <c>gemini-chat</c> ou <c>copilot-session-state</c>.</param>
/// <param name="ApiDurationMs">Tempo de API somado, quando a CLI grava.</param>
/// <param name="Measured">
/// Falso quando o arquivo existe mas ainda nao traz consumo nenhum (ex.: Copilot antigo, que so
/// grava no encerramento da sessao). A etapa vai como "nao medido", nunca como zero.
/// </param>
public sealed record TranscriptUsage(
  long InputTokens,
  long OutputTokens,
  long CacheReadTokens,
  long CacheCreationTokens,
  int Turns,
  IReadOnlyDictionary<string, int> ToolCounts,
  DateTimeOffset? FirstTimestamp,
  DateTimeOffset? LastTimestamp,
  string Source = TranscriptUsageReader.ClaudeSource,
  long? ApiDurationMs = null,
  bool Measured = true)
{
  /// <summary>Quantas ferramentas distintas entram no resumo antes do "+N".</summary>
  private const int MaxToolsInSummary = 15;

  /// <summary>Soma dos quatro contadores: o mesmo criterio do <c>CliUsage.TotalTokens</c> do MAF.</summary>
  public long TotalTokens => InputTokens + OutputTokens + CacheReadTokens + CacheCreationTokens;

  /// <summary>Total de chamadas de ferramenta.</summary>
  public int ToolCalls => ToolCounts.Values.Sum();

  /// <summary>
  /// Resumo das ferramentas usadas, ex.: <c>Read x12, Bash x5, Edit x3</c>, da mais usada para a
  /// menos usada. Nulo quando nenhuma ferramenta foi chamada.
  /// </summary>
  public string? ToolSummary()
  {
    if (ToolCounts.Count == 0) return null;

    var ordered = ToolCounts
      .OrderByDescending(t => t.Value)
      .ThenBy(t => t.Key, StringComparer.Ordinal)
      .ToList();

    var builder = new StringBuilder();
    foreach (var (name, count) in ordered.Take(MaxToolsInSummary))
    {
      if (builder.Length > 0) builder.Append(", ");
      builder.Append(name).Append(" x").Append(count.ToString(CultureInfo.InvariantCulture));
    }
    if (ordered.Count > MaxToolsInSummary)
      builder.Append(", +").Append((ordered.Count - MaxToolsInSummary).ToString(CultureInfo.InvariantCulture));

    return builder.ToString();
  }
}

/// <summary>
/// Le o consumo de tokens e as ferramentas usadas a partir do transcript JSONL do Claude Code.
///
/// <para>So as linhas <c>type=assistant</c> contam consumo. O Claude grava UMA linha por bloco de
/// conteudo da mesma resposta, todas com o mesmo <c>usage</c>: somar linha a linha multiplicaria
/// o gasto pelo numero de blocos. Por isso o uso e agrupado por <c>message.id</c> (ou
/// <c>requestId</c>), guardando o maior valor de cada contador, e so entao somado.</para>
///
/// <para>Funcao pura sobre as linhas; a leitura do arquivo e tolerante a falha e a escrita
/// concorrente da CLI. Linha malformada (a ultima, ainda sendo escrita) e ignorada.</para>
/// </summary>
public static class TranscriptUsageReader
{
  /// <summary>Fonte gravada na etapa quando o consumo vem do transcript do Claude Code.</summary>
  public const string ClaudeSource = "claude-transcript";

  /// <summary>Le o arquivo do transcript. Nulo quando o caminho nao existe ou nao pode ser lido.</summary>
  /// <param name="path">Caminho do JSONL.</param>
  /// <param name="skipSidechain">
  /// Ignora as linhas <c>isSidechain=true</c>: na sessao principal elas sao de subagente, que tem
  /// etapa propria. No transcript do proprio subagente todas sao sidechain, entao ali e false.
  /// </param>
  public static TranscriptUsage? ReadFile(string? path, bool skipSidechain)
  {
    if (string.IsNullOrWhiteSpace(path)) return null;

    try
    {
      if (!File.Exists(path)) return null;

      using var stream = new FileStream(
        path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      using var reader = new StreamReader(stream, Encoding.UTF8);
      return Parse(ReadLines(reader), skipSidechain);
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>Consolida as linhas do transcript.</summary>
  /// <param name="lines">Linhas JSONL.</param>
  /// <param name="skipSidechain">Ignora as linhas de subagente embutidas na sessao principal.</param>
  public static TranscriptUsage Parse(IEnumerable<string> lines, bool skipSidechain = false)
  {
    var usageByMessage = new Dictionary<string, long[]>(StringComparer.Ordinal);
    var tools = new Dictionary<string, int>(StringComparer.Ordinal);
    var seenToolIds = new HashSet<string>(StringComparer.Ordinal);
    DateTimeOffset? first = null;
    DateTimeOffset? last = null;
    var anonymous = 0;

    foreach (var raw in lines)
    {
      if (string.IsNullOrWhiteSpace(raw)) continue;

      JsonDocument document;
      try { document = JsonDocument.Parse(raw); }
      catch (JsonException) { continue; }

      using (document)
      {
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) continue;
        if (skipSidechain && IsTrue(root, "isSidechain")) continue;

        if (Timestamp(root) is { } ts)
        {
          if (first is null || ts < first) first = ts;
          if (last is null || ts > last) last = ts;
        }

        if (Text(root, "type") != "assistant") continue;
        if (!root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object)
          continue;
        if (Text(message, "model") == "<synthetic>") continue;

        var key = Text(message, "id") ?? Text(root, "requestId") ?? $"line-{anonymous++}";
        if (!usageByMessage.TryGetValue(key, out var counters))
        {
          counters = new long[4];
          usageByMessage[key] = counters;
        }

        if (message.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
        {
          counters[0] = Math.Max(counters[0], Number(usage, "input_tokens"));
          counters[1] = Math.Max(counters[1], Number(usage, "output_tokens"));
          counters[2] = Math.Max(counters[2], Number(usage, "cache_read_input_tokens"));
          counters[3] = Math.Max(counters[3], Number(usage, "cache_creation_input_tokens"));
        }

        CountTools(message, tools, seenToolIds);
      }
    }

    return new TranscriptUsage(
      usageByMessage.Values.Sum(c => c[0]),
      usageByMessage.Values.Sum(c => c[1]),
      usageByMessage.Values.Sum(c => c[2]),
      usageByMessage.Values.Sum(c => c[3]),
      usageByMessage.Count,
      tools,
      first,
      last);
  }

  /// <summary>Conta os blocos <c>tool_use</c> da mensagem, uma vez por id de chamada.</summary>
  private static void CountTools(JsonElement message, Dictionary<string, int> tools, HashSet<string> seenToolIds)
  {
    if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) return;

    foreach (var block in content.EnumerateArray())
    {
      if (block.ValueKind != JsonValueKind.Object || Text(block, "type") != "tool_use") continue;

      var name = Text(block, "name");
      if (string.IsNullOrWhiteSpace(name)) continue;

      var id = Text(block, "id");
      if (id is not null && !seenToolIds.Add(id)) continue;

      tools[name] = tools.TryGetValue(name, out var count) ? count + 1 : 1;
    }
  }

  internal static IEnumerable<string> ReadLines(StreamReader reader)
  {
    while (reader.ReadLine() is { } line) yield return line;
  }

  internal static DateTimeOffset? Timestamp(JsonElement root)
    => Text(root, "timestamp") is { } raw
       && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var ts)
      ? ts.ToUniversalTime()
      : null;

  internal static string? Text(JsonElement element, string property)
    => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
      ? value.GetString()
      : null;

  internal static bool IsTrue(JsonElement element, string property)
    => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

  internal static long Number(JsonElement element, string property)
    => element.TryGetProperty(property, out var value)
       && value.ValueKind == JsonValueKind.Number
       && value.TryGetInt64(out var number)
       && number > 0
      ? number
      : 0;
}
