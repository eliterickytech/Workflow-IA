using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Shared.Reports;

/// <summary>
/// Logica pura do relatorio semanal do lider (porta das funcoes do <c>script.py</c>:
/// <c>sum_worklog_seconds</c>, <c>format_seconds</c>, <c>week_range_brt</c>,
/// <c>build_issue_link</c> e <c>render_report</c>). Sem IO nem rede — recebe os nodes
/// JSON ja coletados do Jira e devolve o Markdown pronto. Todo texto proprio e ASCII;
/// os dados dinamicos do Jira passam verbatim (como no .py).
/// </summary>
public static class WeeklyReportRenderer
{
  private static readonly TimeSpan BrtOffset = TimeSpan.FromHours(-3);

  /// <summary>Uma issue de atividade com o tempo (segundos) apontado pelo usuario no periodo.</summary>
  public sealed record ScoredIssue(JsonObject Issue, int Seconds);

  /// <summary>Janela da semana: segunda 00:00, sexta 23:59 e o numero ISO da semana.</summary>
  public readonly record struct WeekRange(DateTime Inicio, DateTime Fim, int SemanaIso);

  /// <summary>Template embutido (fallback quando <c>template.md</c> da skill nao existe).</summary>
  public const string DefaultTemplate =
    "# Relatorio Semanal de Atividades\n\n"
    + "**Periodo:** {periodo_inicio} a {periodo_fim}\n"
    + "**Profissional:** {display} (`{user}`)\n"
    + "**Destinatario:** {lider}\n"
    + "**Data de envio:** sexta-feira {data_envio}\n\n"
    + "---\n\n"
    + "## Atividades Realizadas na Semana\n\n"
    + "| ISSUE | Resumo | Tipo | Status | Tempo Gasto |\n"
    + "|-------|--------|------|--------|-------------|\n"
    + "{tabela_atividades}\n\n"
    + "**Total de tempo registrado:** {total_tempo} em {total_atividades} atividades.\n\n"
    + "---\n\n"
    + "## Tarefas Atuais (Em Andamento)\n\n"
    + "{lista_em_andamento}\n\n"
    + "---\n\n"
    + "## Impedimentos\n\n"
    + "{lista_impedimentos}\n\n"
    + "---\n\n"
    + "## Observacoes\n\n"
    + "_(espaco livre para complementar antes do envio)_\n\n"
    + "---\n\n"
    + "_Relatorio gerado automaticamente pelo PeopleBudget Orchestrator em {timestamp}._\n";

  /// <summary>
  /// Soma os <c>timeSpentSeconds</c> dos worklogs cujo autor e <paramref name="user"/> e cujo
  /// <c>started</c> (primeiros 19 chars, formato <c>yyyy-MM-ddTHH:mm:ss</c>) cai em
  /// [<paramref name="inicio"/>, <paramref name="fim"/>]. Timestamp comparado como hora de parede
  /// (offset ignorado), identico ao <c>sum_worklog_seconds</c> do .py.
  /// </summary>
  public static int SumWorklogSeconds(JsonArray worklogs, string user, DateTime inicio, DateTime fim)
  {
    var total = 0;
    foreach (var node in worklogs)
    {
      if (node is not JsonObject worklog)
        continue;

      var author = (worklog["author"] as JsonObject)?["name"];
      if (Str(author) != user)
        continue;

      var startedStr = Str(worklog["started"]) ?? string.Empty;
      var head = startedStr.Length >= 19 ? startedStr[..19] : startedStr;
      if (!DateTime.TryParseExact(head, "yyyy-MM-ddTHH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var started))
        continue;

      if (started >= inicio && started <= fim)
        total += AsInt(worklog["timeSpentSeconds"]);
    }
    return total;
  }

  /// <summary>Formata segundos como <c>Xh Ym</c>; <c>Sem apontamento</c> quando &lt;= 0.</summary>
  public static string FormatSeconds(int seconds)
  {
    if (seconds <= 0)
      return "Sem apontamento";
    var hours = seconds / 3600;
    var minutes = seconds % 3600 / 60;
    return $"{hours}h {minutes:D2}m";
  }

  /// <summary>
  /// Segunda 00:00:00 a sexta 23:59:59 da semana corrente em BRT (UTC-3), mais o
  /// numero ISO da semana da segunda. <paramref name="nowUtc"/> torna a funcao pura/testavel.
  /// </summary>
  public static WeekRange WeekRangeBrt(DateTimeOffset nowUtc)
  {
    var now = nowUtc.ToOffset(BrtOffset).DateTime;
    var diffToMonday = ((int)now.DayOfWeek + 6) % 7;
    var monday = now.Date.AddDays(-diffToMonday);
    var friday = monday.AddDays(4).AddHours(23).AddMinutes(59).AddSeconds(59);
    var isoWeek = ISOWeek.GetWeekOfYear(monday);
    return new WeekRange(monday, friday, isoWeek);
  }

  /// <summary>Link Markdown da issue: <c>[KEY](&lt;host/browse/KEY&gt;)</c>.</summary>
  public static string BuildIssueLink(string host, string key)
    => $"[{key}](<{host}/browse/{key}>)";

  /// <summary>
  /// Substitui os placeholders <c>{chave}</c> do <paramref name="template"/> (porta do
  /// <c>str.format()</c>/<c>render_report</c> do .py) e devolve o Markdown com quebras <c>\n</c>.
  /// </summary>
  public static string RenderReport(
    string template,
    DateTime inicio,
    DateTime fim,
    string user,
    string display,
    string lider,
    string host,
    IReadOnlyList<ScoredIssue> atividades,
    IReadOnlyList<JsonObject> emAndamento,
    IReadOnlyList<JsonObject> impedimentos,
    int totalSeconds,
    DateTime generatedAt)
  {
    var values = new Dictionary<string, string>(StringComparer.Ordinal)
    {
      ["periodo_inicio"] = inicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
      ["periodo_fim"] = fim.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
      ["display"] = display,
      ["user"] = user,
      ["lider"] = string.IsNullOrEmpty(lider) ? "Lider Direta" : lider,
      ["data_envio"] = fim.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
      ["tabela_atividades"] = RenderAtividades(host, atividades),
      ["total_atividades"] = atividades.Count.ToString(CultureInfo.InvariantCulture),
      ["total_tempo"] = FormatSeconds(totalSeconds),
      ["lista_em_andamento"] = RenderEmAndamento(host, emAndamento),
      ["lista_impedimentos"] = RenderImpedimentos(host, impedimentos),
      ["timestamp"] = generatedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
    };

    var rendered = Regex.Replace(
      template,
      @"\{(\w+)\}",
      match => values.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);

    return rendered.Replace("\r\n", "\n").Replace("\r", "\n");
  }

  private static string RenderAtividades(string host, IReadOnlyList<ScoredIssue> atividades)
  {
    if (atividades.Count == 0)
      return "_Nenhuma atividade registrada no periodo._";

    var rows = new List<string>(atividades.Count);
    foreach (var item in atividades)
    {
      var fields = item.Issue["fields"] as JsonObject ?? new JsonObject();
      var link = BuildIssueLink(host, Str(item.Issue["key"]) ?? string.Empty);
      var tipo = NameOr(fields, "issuetype");
      var status = NameOr(fields, "status");
      var tempo = FormatSeconds(item.Seconds);
      var summarySafe = SummarySafe(fields);
      rows.Add($"| {link} | {summarySafe} | {tipo} | {status} | {tempo} |");
    }
    return string.Join("\n", rows);
  }

  private static string RenderEmAndamento(string host, IReadOnlyList<JsonObject> emAndamento)
  {
    if (emAndamento.Count == 0)
      return "_Nenhuma tarefa em andamento._";

    var rows = new List<string>(emAndamento.Count);
    foreach (var item in emAndamento)
    {
      var fields = item["fields"] as JsonObject ?? new JsonObject();
      var link = BuildIssueLink(host, Str(item["key"]) ?? string.Empty);
      var status = NameOr(fields, "status");
      var prioridade = NameOr(fields, "priority");
      var summarySafe = SummarySafe(fields);
      rows.Add($"- {link} - {summarySafe} - *Status:* {status} - *Prioridade:* {prioridade}");
    }
    return string.Join("\n", rows);
  }

  private static string RenderImpedimentos(string host, IReadOnlyList<JsonObject> impedimentos)
  {
    if (impedimentos.Count == 0)
      return "Sem impedimentos no periodo.";

    var rows = new List<string>(impedimentos.Count);
    foreach (var item in impedimentos)
    {
      var fields = item["fields"] as JsonObject ?? new JsonObject();
      var link = BuildIssueLink(host, Str(item["key"]) ?? string.Empty);
      var status = NameOr(fields, "status");
      var summarySafe = SummarySafe(fields);
      rows.Add($"- {link} - {summarySafe} - *Status:* {status}");
    }
    return string.Join("\n", rows);
  }

  /// <summary>Resumo da issue com o pipe escapado para nao quebrar a tabela Markdown.</summary>
  private static string SummarySafe(JsonObject fields)
    => (Str(fields["summary"]) ?? string.Empty).Replace("|", "\\|");

  /// <summary>Le <c>fields.&lt;key&gt;.name</c>, ou <c>-</c> quando ausente (porta do <c>(x or {}).get("name","-")</c>).</summary>
  private static string NameOr(JsonObject fields, string key)
  {
    if (fields[key] is JsonObject obj && Str(obj["name"]) is { } name)
      return name;
    return "-";
  }

  private static string? Str(JsonNode? node)
    => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

  private static int AsInt(JsonNode? node)
  {
    if (node is JsonValue value)
    {
      if (value.TryGetValue<int>(out var i)) return i;
      if (value.TryGetValue<long>(out var l)) return (int)l;
      if (value.TryGetValue<double>(out var d)) return (int)d;
    }
    return 0;
  }
}
