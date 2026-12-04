using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Valida o consenso da Mesa Redonda do workflow-sdd-simple (porta do
/// <c>meeting_consensus.py</c>). Exit: 0 consenso unanime dentro do tempo,
/// 1 voto ausente / NAO APROVO / time-budget estourado, 2 ata nao encontrada.
///
/// <para>O time-budget e medido em tempo EFETIVO (RIC-254): as duracoes vem dos stepRuns do
/// espelho de tracking, resolvido por <c>--tracking</c>, por <c>--issue</c> ou pelo
/// <c>tracking.json</c> irmao da ata. Sem nenhuma dessas fontes o budget nao e avaliado.</para>
/// </summary>
public sealed class MeetingConsensusTool(IProjectPaths paths, ILocalMirror? mirror = null) : ITool
{
  public string Name => "meeting_consensus";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var ata = args.Get("ata");
    if (string.IsNullOrWhiteSpace(ata))
    {
      Console.WriteLine("[ERRO] --ata obrigatorio.");
      return ToolExit.Usage;
    }

    var path = ValidatorSupport.Resolve(paths, ata);
    var content = ValidatorSupport.ReadOrNull(path);
    if (content is null && !Path.IsPathRooted(ata))
    {
      path = Path.GetFullPath(ata);
      content = ValidatorSupport.ReadOrNull(path);
    }
    if (content is null)
    {
      Console.WriteLine($"[ERRO] ata nao encontrada: {ata}");
      return ToolExit.Usage;
    }

    var participants = ParseParticipants(args.GetOr(
      "participants", string.Join(",", MeetingConsensusRule.DefaultParticipants)));
    var timeBudgetMin = args.GetDouble("time-budget-min", MeetingConsensusRule.DefaultTimeBudgetMin);

    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine("  Validacao de Consenso - Mesa Redonda");
    Console.WriteLine($"  Ata: {Path.GetFileName(path)}");
    Console.WriteLine(bar);

    var effectiveMinutes = MeetingConsensusRule.SumEffectiveMinutes(
      StepDurationsSeconds(args, path));

    var result = MeetingConsensusRule.Evaluate(content, participants, timeBudgetMin, effectiveMinutes);
    foreach (var line in result.Lines)
      Console.WriteLine(line);

    Console.WriteLine();
    Console.WriteLine(new string('-', 70));
    foreach (var line in result.FooterLines)
      Console.WriteLine(line);

    return result.Exit;
  }

  /// <summary>
  /// Duracoes dos stepRuns do espelho de tracking, em segundos. Null quando nenhuma fonte
  /// de tracking foi encontrada — a regra trata isso como "budget nao avaliado".
  /// </summary>
  /// <param name="args">Argumentos da linha de comando (<c>--tracking</c>, <c>--issue</c>).</param>
  /// <param name="ataPath">Caminho ja resolvido da ata, base do fallback por irmao.</param>
  private IEnumerable<double?>? StepDurationsSeconds(ArgList args, string ataPath)
  {
    var state = LoadTracking(args, ataPath);
    if (state?["steps"] is not JsonArray steps) return null;

    var durations = new List<double?>();
    foreach (var step in steps)
    {
      if (step?["duration_seconds"] is not JsonValue value) continue;
      durations.Add(value.TryGetValue<double>(out var seconds) ? seconds : null);
    }
    return durations;
  }

  /// <summary>Documento de tracking, por caminho explicito, por ISSUE ou irmao da ata.</summary>
  /// <param name="args">Argumentos da linha de comando.</param>
  /// <param name="ataPath">Caminho ja resolvido da ata.</param>
  private JsonObject? LoadTracking(ArgList args, string ataPath)
  {
    if (args.Get("tracking") is { Length: > 0 } explicitPath)
      return ReadJson(ValidatorSupport.Resolve(paths, explicitPath)) ?? ReadJson(explicitPath);

    if (mirror is not null && args.Get("issue") is { Length: > 0 } issue)
    {
      var fromMirror = mirror.Load(issue);
      if (fromMirror["steps"] is JsonArray) return fromMirror;
    }

    var sibling = Path.Combine(Path.GetDirectoryName(ataPath) ?? ".", "tracking.json");
    return ReadJson(sibling);
  }

  private static JsonObject? ReadJson(string path)
  {
    try
    {
      return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject : null;
    }
    catch (Exception)
    {
      return null;
    }
  }

  private static IReadOnlyList<string> ParseParticipants(string csv)
  {
    var list = new List<string>();
    foreach (var part in csv.Split(','))
    {
      var trimmed = part.Trim();
      if (trimmed.Length > 0) list.Add(trimmed);
    }
    return list;
  }
}
