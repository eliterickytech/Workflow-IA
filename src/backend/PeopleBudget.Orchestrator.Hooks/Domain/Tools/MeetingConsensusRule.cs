using System.Globalization;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Regra pura da validacao de consenso da Mesa Redonda do workflow-sdd-simple
/// (porta do <c>meeting_consensus.py</c>): parseia timestamps, rounds e o bloco
/// de "Votacao Final" da ata e verifica consenso unanime dentro do time-budget.
/// Sem IO — recebe o texto da ata ja lido.
/// </summary>
public static class MeetingConsensusRule
{
  /// <summary>Participantes padrao da Mesa Redonda (identico ao .py).</summary>
  public static readonly string[] DefaultParticipants =
  [
    "roundtable_facilitator",
    "product_owner",
    "requirements_analyst",
    "systems_architect",
    "expert_developer",
    "frontend_specialist",
  ];

  /// <summary>Time-budget padrao em minutos (identico ao .py).</summary>
  public const double DefaultTimeBudgetMin = 15;

  /// <summary>Dados extraidos da ata: timestamps, rounds executados e votos finais.</summary>
  public sealed class ParsedAta
  {
    public string? StartedAt { get; init; }
    public string? EndedAt { get; init; }
    public int Rounds { get; init; }
    public IReadOnlyDictionary<string, string> Votes { get; init; }
      = new Dictionary<string, string>(StringComparer.Ordinal);
  }

  /// <summary>
  /// Le a ata e extrai timestamps (<c>**Inicio:**</c>/<c>**Fim:**</c>), a
  /// quantidade de rounds (<c>### Round N</c>) e os votos do bloco
  /// <c>## Votacao Final</c>.
  /// </summary>
  public static ParsedAta Parse(string text)
  {
    string? startedAt = null;
    string? endedAt = null;

    var mStart = Regex.Match(text, @"\*\*Inicio:\*\*\s+([0-9T:\-\s\.]+)");
    if (mStart.Success) startedAt = mStart.Groups[1].Value.Trim();

    var mEnd = Regex.Match(text, @"\*\*Fim:\*\*\s+([0-9T:\-\s\.]+)");
    if (mEnd.Success) endedAt = mEnd.Groups[1].Value.Trim();

    var rounds = Regex.Matches(text, @"^###\s+Round\s+\d+", RegexOptions.Multiline).Count;

    var votes = new Dictionary<string, string>(StringComparer.Ordinal);
    var mBlock = Regex.Match(
      text,
      @"##\s+Votacao\s+Final\s*(.*?)(?:\n##\s|\z)",
      RegexOptions.Singleline | RegexOptions.IgnoreCase);
    if (mBlock.Success)
    {
      var block = mBlock.Groups[1].Value;
      foreach (Match m in Regex.Matches(
        block,
        @"^\s*-\s*([a-z_]+)\s*:\s*(APROVO|NAO\s*APROVO|ABSTENCAO)\b",
        RegexOptions.Multiline | RegexOptions.IgnoreCase))
      {
        var agent = m.Groups[1].Value.Trim().ToLowerInvariant();
        var vote = m.Groups[2].Value.Trim().ToUpperInvariant().Replace(" ", "_");
        votes[agent] = vote;
      }
    }

    return new ParsedAta
    {
      StartedAt = startedAt,
      EndedAt = endedAt,
      Rounds = rounds,
      Votes = votes,
    };
  }

  /// <summary>
  /// Calcula a duracao em minutos entre dois timestamps ISO 8601 (com ou sem
  /// 'T'). Retorna null se algum estiver ausente ou nao puder ser parseado.
  /// </summary>
  public static double? ComputeDurationMinutes(string? start, string? end)
  {
    if (string.IsNullOrEmpty(start) || string.IsNullOrEmpty(end))
      return null;
    if (!TryParse(start, out var startDt) || !TryParse(end, out var endDt))
      return null;
    return (endDt - startDt).TotalMinutes;
  }

  private static bool TryParse(string value, out DateTimeOffset result)
    => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);

  /// <summary>
  /// Tempo EFETIVO de mesa em minutos: soma das duracoes dos stepRuns. Retorna null quando
  /// nao ha nenhuma duracao conhecida — caso em que o time-budget nao tem como ser julgado
  /// e vira WARN, nunca reprovacao.
  /// </summary>
  /// <param name="stepDurationsSeconds">Duracoes dos stepRuns em segundos; entradas nulas sao ignoradas.</param>
  public static double? SumEffectiveMinutes(IEnumerable<double?>? stepDurationsSeconds)
  {
    if (stepDurationsSeconds is null) return null;

    var total = 0d;
    var any = false;
    foreach (var seconds in stepDurationsSeconds)
    {
      if (seconds is not { } value || value < 0) continue;
      total += value;
      any = true;
    }

    return any ? total / 60d : null;
  }

  /// <summary>
  /// Avalia a ata: monta as linhas do relatorio (corpo + rodape) e determina o
  /// exit. Reprova se algum voto estiver ausente, se houver NAO APROVO ou se o
  /// TEMPO EFETIVO estourar o time-budget.
  ///
  /// <para>O time-budget e julgado pelo tempo EFETIVO de mesa (soma das duracoes dos
  /// stepRuns), nao pelo relogio de parede (RIC-254). A parede inclui toda a espera ociosa
  /// entre turnos — numa execucao real deu 948 min contra 15 de budget, sendo ~75 min de
  /// trabalho: o criterio reprovou por tempo que ninguem gastou e queimou um gate humano.
  /// A parede continua no relatorio como WARN, porque atividade arrastada por dias e
  /// informacao util, mas ela NAO reprova.</para>
  /// </summary>
  /// <param name="text">Texto da ata ja lido.</param>
  /// <param name="participants">Participantes cujo voto e obrigatorio.</param>
  /// <param name="timeBudgetMin">Budget em minutos de tempo efetivo.</param>
  /// <param name="effectiveMinutes">Tempo efetivo somado dos stepRuns; null quando
  /// indisponivel, caso em que o budget nao e avaliado.</param>
  public static MeetingConsensusResult Evaluate(
    string text,
    IReadOnlyList<string> participants,
    double timeBudgetMin,
    double? effectiveMinutes = null)
  {
    var parsed = Parse(text);
    var result = new MeetingConsensusResult();

    result.Line($"  Inicio: {parsed.StartedAt ?? "(nao registrado)"}");
    result.Line($"  Fim:    {parsed.EndedAt ?? "(nao registrado)"}");
    result.Line($"  Rounds executados: {parsed.Rounds}");
    result.Line("");

    var wall = ComputeDurationMinutes(parsed.StartedAt, parsed.EndedAt);
    if (wall is null)
    {
      result.Line("  [WARN] Nao foi possivel computar a parede (timestamps ausentes ou invalidos).");
    }
    else
    {
      var wallFlag = wall.Value <= timeBudgetMin ? "OK  " : "WARN";
      result.Line(
        $"  [{wallFlag}] Parede: {wall.Value.ToString("F1", CultureInfo.InvariantCulture)} min "
        + "(inclui espera ociosa entre turnos; nao reprova)");
    }

    var budgetExceeded = false;
    if (effectiveMinutes is null)
    {
      result.Line(
        "  [WARN] Tempo efetivo indisponivel (sem duracoes de stepRun no tracking); "
        + "time-budget nao avaliado.");
    }
    else
    {
      budgetExceeded = effectiveMinutes.Value > timeBudgetMin;
      var flag = budgetExceeded ? "FAIL" : "OK  ";
      result.Line(
        $"  [{flag}] Tempo efetivo: {effectiveMinutes.Value.ToString("F1", CultureInfo.InvariantCulture)} min "
        + $"(budget: {timeBudgetMin.ToString("F0", CultureInfo.InvariantCulture)} min)");
      if (budgetExceeded) result.MarkFailed();
    }

    result.Line("");
    result.Line("  Votacao Final por participante:");

    var missing = new List<string>();
    var rejected = new List<string>();
    foreach (var agent in participants)
    {
      var padded = agent.PadRight(40);
      if (!parsed.Votes.TryGetValue(agent, out var vote))
      {
        missing.Add(agent);
        result.Line($"    [FAIL] {padded} -> voto AUSENTE");
        result.MarkFailed();
      }
      else if (vote == "APROVO")
      {
        result.Line($"    [OK  ] {padded} -> APROVO");
      }
      else if (vote == "NAO_APROVO")
      {
        rejected.Add(agent);
        result.Line($"    [FAIL] {padded} -> NAO APROVO");
        result.MarkFailed();
      }
      else if (vote == "ABSTENCAO")
      {
        result.Line($"    [WARN] {padded} -> ABSTENCAO (sem efeito no consenso)");
      }
      else
      {
        result.Line($"    [FAIL] {padded} -> voto desconhecido: {vote}");
        result.MarkFailed();
      }
    }

    if (result.Failed)
    {
      var problems = new List<string>();
      if (missing.Count > 0)
        problems.Add($"votos ausentes: {string.Join(", ", missing)}");
      if (rejected.Count > 0)
        problems.Add($"NAO APROVO de: {string.Join(", ", rejected)}");
      if (budgetExceeded && effectiveMinutes is { } effective)
        problems.Add(
          $"time-budget estourado em tempo efetivo ({effective.ToString("F1", CultureInfo.InvariantCulture)}min "
          + $"> {timeBudgetMin.ToString("F0", CultureInfo.InvariantCulture)}min)");
      result.FooterLine($"Resultado: FALHA. {string.Join("; ", problems)}");
      result.FooterLine(
        "Acao sugerida: rodar mais um round de discussao OU encerrar com "
        + "consenso parcial (decisao humana via Gate).");
    }
    else
    {
      result.FooterLine("Resultado: SUCESSO. Consenso unanime alcancado dentro do tempo.");
    }

    return result;
  }
}

/// <summary>
/// Resultado puro da validacao de consenso: linhas do corpo do relatorio,
/// linhas do rodape (mensagem de "Resultado:") e o exit. A tool apenas imprime
/// e devolve <see cref="Exit"/>.
/// </summary>
public sealed class MeetingConsensusResult
{
  private readonly List<string> _lines = [];
  private readonly List<string> _footer = [];

  public IReadOnlyList<string> Lines => _lines;
  public IReadOnlyList<string> FooterLines => _footer;
  public bool Failed { get; private set; }

  public void Line(string text) => _lines.Add(text);

  public void FooterLine(string text) => _footer.Add(text);

  public void MarkFailed() => Failed = true;

  /// <summary>1 se algo reprovou; 0 se consenso unanime dentro do tempo.</summary>
  public int Exit => Failed ? ToolExit.Fail : ToolExit.Ok;
}
