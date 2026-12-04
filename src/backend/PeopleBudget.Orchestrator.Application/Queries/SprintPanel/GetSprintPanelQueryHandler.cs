using System.Globalization;
using System.Text;
using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

/// <summary>Credencial do tracker ausente ou recusada. O controller devolve 424
/// para orientar o cadastro pessoal sem invalidar a sessao do Portal.</summary>
public sealed class TrackerCredentialException : Exception
{
  public TrackerCredentialException(string message, bool expired) : base(message)
    => Expired = expired;

  /// <summary>Verdadeiro quando o Jira recusou a credencial (401/403); falso quando
  /// nao ha tracker cadastrado.</summary>
  public bool Expired { get; }
}

public class GetSprintPanelQueryHandler : IRequestHandler<GetSprintPanelQuery, SprintPanelDto>
{
  private const decimal LateThresholdPercentagePoints = -10m;

  private static readonly Dictionary<string, string> BucketLabels = new(StringComparer.Ordinal)
  {
    [SprintPanelBuckets.Todo] = "A fazer",
    [SprintPanelBuckets.Development] = "Desenvolvimento",
    [SprintPanelBuckets.CodeReview] = "Code review",
    [SprintPanelBuckets.Testing] = "Teste de aceitacao",
    [SprintPanelBuckets.Done] = "Concluido",
  };

  private readonly IJiraSprintReader _reader;
  private readonly ISprintPanelSettingsProvider _settings;
  private readonly TimeProvider _clock;

  public GetSprintPanelQueryHandler(
    IJiraSprintReader reader, ISprintPanelSettingsProvider settings, TimeProvider clock)
  {
    _reader = reader;
    _settings = settings;
    _clock = clock;
  }

  public async Task<SprintPanelDto> Handle(GetSprintPanelQuery query, CancellationToken ct)
  {
    var settings = await _settings.GetAsync(query.ProjectId, ct);

    var jiraQuery = new JiraSprintQuery(
      settings.ProjectKey,
      query.Mode == ESprintPanelFilterMode.NamedSprint ? query.SprintName : null,
      query.Mode == ESprintPanelFilterMode.DateRange ? query.StartDate : null,
      query.Mode == ESprintPanelFilterMode.DateRange ? query.EndDate : null,
      query.OnlyMine,
      settings.ResolveTeam(query.Team).BoardIds);

    var result = await _reader.GetSprintSnapshotAsync(query.UserId, jiraQuery, ct);
    if (result.Snapshot is null)
    {
      throw result.Error switch
      {
        EJiraSprintReadError.NotConfigured => new TrackerCredentialException(
          "Tracker Jira nao configurado. Cadastre host e token em Configuracao pessoal.", false),
        EJiraSprintReadError.Unauthorized => new TrackerCredentialException(
          "O token do Jira expirou ou foi recusado. Atualize o token em Configuracao pessoal.", true),
        _ => new InvalidOperationException(
          result.Message ?? "Nao foi possivel ler a sprint no Jira."),
      };
    }

    return Aggregate(result.Snapshot, settings, query, _clock.GetUtcNow().UtcDateTime);
  }

  /// <summary>Monta o painel a partir do snapshot. Separado do Handle para ser
  /// testavel sem tracker nem relogio reais.</summary>
  internal static SprintPanelDto Aggregate(
    JiraSprintSnapshot snapshot,
    SprintPanelSettings settings,
    GetSprintPanelQuery query,
    DateTime nowUtc)
  {
    var byBucket = new Dictionary<string, List<JiraBoardIssue>>(StringComparer.Ordinal);
    var statusesByBucket = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
    foreach (var bucket in SprintPanelBuckets.DisplayOrder)
    {
      byBucket[bucket] = [];
      statusesByBucket[bucket] = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    var unmapped = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    var excluded = new List<JiraBoardIssue>();
    var personalUnmapped = new List<JiraBoardIssue>();

    foreach (var issue in snapshot.Issues)
    {
      var bucket = ResolveIssueBucket(issue, settings, query.OnlyMine);
      if (bucket is null or "unmapped")
      {
        unmapped.Add(issue.Status);
        if (query.OnlyMine)
        {
          personalUnmapped.Add(issue);
          continue;
        }
        byBucket[SprintPanelBuckets.Todo].Add(issue);
        statusesByBucket[SprintPanelBuckets.Todo].Add(issue.Status);
        continue;
      }

      if (bucket == SprintPanelBuckets.Excluded)
      {
        excluded.Add(issue);
        continue;
      }

      byBucket[bucket].Add(issue);
      statusesByBucket[bucket].Add(issue.Status);
    }

    var buckets = SprintPanelBuckets.DisplayOrder
      .Select(bucket => new SprintPanelBucketDto(
        bucket,
        BucketLabels[bucket],
        Tally(byBucket[bucket]),
        [.. statusesByBucket[bucket]]))
      .ToList();

    var considered = byBucket.Values.SelectMany(list => list).ToList();
    var committed = Tally(considered);
    var done = Tally(byBucket[SprintPanelBuckets.Done]);
    var inProgress = Tally(SprintPanelBuckets.InProgress.SelectMany(b => byBucket[b]));

    var period = ResolvePeriod(snapshot.Sprint, query, nowUtc);
    var pace = ResolvePace(committed, done, period);

    var withoutEstimate = considered.Count(i => !i.HasEstimate);
    var coverage = new SprintPanelCoverageDto(
      considered.Count,
      withoutEstimate,
      Percent(considered.Count - withoutEstimate, considered.Count),
      snapshot.SubTasksExcluded);

    var rework = query.OnlyMine
      ? (snapshot.VerifiedRework ?? []).Where(r =>
          ResolveBucket(r.Maintenance.Status, settings) != SprintPanelBuckets.Excluded)
        .DistinctBy(r => r.Maintenance.Key, StringComparer.OrdinalIgnoreCase)
        .Select(r => new SprintPanelReworkDto(r.Maintenance.Key, r.Maintenance.Summary,
          r.Maintenance.Status, ResolveBucket(r.Maintenance.Status, settings) ?? SprintPanelBuckets.Todo,
          r.Maintenance.AssigneeName, r.Maintenance.StoryPoints, r.OriginKey, r.OriginLinkType,
          r.QaName, r.ReportedAt,
          snapshot.Host is null ? null : $"{snapshot.Host.TrimEnd('/')}/browse/{r.Maintenance.Key}",
          snapshot.Host is null ? null : $"{snapshot.Host.TrimEnd('/')}/browse/{r.OriginKey}"))
        .OrderBy(r => r.Key, StringComparer.Ordinal).ToList()
      : considered.Concat(excluded)
      .Where(i => settings.ReworkIssueTypes.Contains(i.IssueType, StringComparer.OrdinalIgnoreCase))
      .Select(i => ToRework(i, settings))
      .OrderBy(r => r.Bucket == SprintPanelBuckets.Excluded ? 1 : 0)
      .ThenBy(r => r.OriginKey is null ? 0 : 1)
      .ThenBy(r => r.Key, StringComparer.Ordinal)
      .ToList();

    var issues = considered.Concat(excluded).Concat(personalUnmapped)
      .Select(i => ToIssue(i, settings, snapshot.Host, period.StartDate, query.OnlyMine))
      .OrderByDescending(i => i.DevelopmentEvidence?.CompletedAt)
      .ThenBy(i => BucketRank(i.Bucket))
      .ThenBy(i => i.Key, StringComparer.Ordinal)
      .ToList();

    return new SprintPanelDto(
      period,
      committed,
      buckets,
      inProgress,
      pace,
      coverage,
      rework,
      query.OnlyMine ? new SprintPanelTallyDto(rework.Count, rework.Sum(r => r.EstimatedDays))
        : Tally(considered.Where(i =>
          settings.ReworkIssueTypes.Contains(i.IssueType, StringComparer.OrdinalIgnoreCase))),
      issues,
      [.. unmapped],
      nowUtc);
  }

  /// <summary>Primeiro bucket cujo mapa contem o status. Null quando nao mapeado —
  /// o chamador registra o aviso em vez de engolir a issue.</summary>
  private static string? ResolveBucket(string status, SprintPanelSettings settings)
  {
    foreach (var (bucket, names) in settings.StatusMap)
    {
      if (names.Contains(status, StringComparer.OrdinalIgnoreCase)) return bucket;
    }
    return null;
  }

  private static string? ResolveIssueBucket(JiraBoardIssue issue, SprintPanelSettings settings, bool onlyMine)
  {
    if (onlyMine)
    {
      var status = NormalizeStatus(issue.Status);
      if (status is "cancelado" or "canceled" or "duplicate") return SprintPanelBuckets.Excluded;
      if (status is "backlog" or "comprometido" or "open" or "a fazer") return SprintPanelBuckets.Todo;
      if (status is "em desenvolvimento" or "desenvolvimento concluido") return SprintPanelBuckets.Development;
      if (status is "em code review" or "code review concluido") return SprintPanelBuckets.CodeReview;
      if (status is "em teste de aceitacao") return SprintPanelBuckets.Testing;
      if (status is "teste de aceitacao concluido" or "concluido" or "closed" or "done" or "fechado")
        return SprintPanelBuckets.Done;
      var configured = ResolveBucket(issue.Status, settings);
      return configured ?? "unmapped";
    }
    var bucket = ResolveBucket(issue.Status, settings);
    return bucket;
  }

  private static string NormalizeStatus(string value) => string.Concat(value.Normalize(NormalizationForm.FormD)
    .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

  private static SprintPanelTallyDto Tally(IEnumerable<JiraBoardIssue> issues)
  {
    var list = issues as ICollection<JiraBoardIssue> ?? [.. issues];
    return new SprintPanelTallyDto(list.Count, list.Sum(i => i.StoryPoints));
  }

  /// <summary>
  /// Se a issue e escopo que entrou depois do planejamento: criada com a sprint ja em curso.
  ///
  /// <para>Null quando nao da para afirmar — sprint sem data de inicio, ou issue sem data de
  /// criacao. A tela mostra "—", nao "planejada": dizer que foi planejada sem ter como saber
  /// seria esconder escopo extra em vez de sinalizar.</para>
  /// </summary>
  private static bool? AddedAfterSprintStart(DateTime? createdAt, DateOnly? sprintStart)
  {
    if (createdAt is not { } created || sprintStart is not { } start) return null;
    return DateOnly.FromDateTime(created.ToUniversalTime()) > start;
  }

  /// <summary>Ordem de exibicao do bucket na tabela. Bucket fora do fluxo do board
  /// (cancelada, duplicada) nao esta no DisplayOrder e vai para o fim.</summary>
  private static int BucketRank(string bucket)
  {
    var index = Array.IndexOf(SprintPanelBuckets.DisplayOrder, bucket);
    return index < 0 ? int.MaxValue : index;
  }

  /// <summary>Issue no formato da tabela do painel, com o link para o Jira ja montado —
  /// a tela nao conhece o host do tracker.</summary>
  private static SprintPanelIssueDto ToIssue(
    JiraBoardIssue issue, SprintPanelSettings settings, string? host, DateOnly? sprintStart, bool onlyMine) =>
    new(
      issue.Key,
      string.IsNullOrWhiteSpace(host) ? null : $"{host.TrimEnd('/')}/browse/{issue.Key}",
      issue.Summary,
      issue.Status,
      ResolveIssueBucket(issue, settings, onlyMine) ?? SprintPanelBuckets.Todo,
      issue.AssigneeName,
      issue.StoryPoints,
      AddedAfterSprintStart(issue.CreatedAt, sprintStart),
      issue.DevelopmentEvidence,
      issue.DeveloperName);

  private static SprintPanelReworkDto ToRework(JiraBoardIssue issue, SprintPanelSettings settings)
  {
    var link = issue.Links.FirstOrDefault(l =>
      settings.ReworkOriginLinkTypes.Count == 0
      || settings.ReworkOriginLinkTypes.Contains(l.TypeName, StringComparer.OrdinalIgnoreCase));

    return new SprintPanelReworkDto(
      issue.Key,
      issue.Summary,
      issue.Status,
      ResolveBucket(issue.Status, settings) ?? SprintPanelBuckets.Todo,
      issue.AssigneeName,
      issue.StoryPoints,
      link?.TargetKey,
      link?.TypeName);
  }

  private static SprintPanelPeriodDto ResolvePeriod(
    JiraSprintInfo? sprint, GetSprintPanelQuery query, DateTime nowUtc)
  {
    var start = query.Mode == ESprintPanelFilterMode.DateRange ? query.StartDate : sprint?.StartDate;
    var end = query.Mode == ESprintPanelFilterMode.DateRange ? query.EndDate : sprint?.EndDate;

    if (start is null || end is null || end < start)
      return new SprintPanelPeriodDto(sprint?.Name, start, end, 0, 0);

    var total = BusinessDaysBetween(start.Value, end.Value);
    var today = DateOnly.FromDateTime(nowUtc);
    var elapsedEnd = today > end.Value ? end.Value : today;
    var elapsed = today < start.Value ? 0 : BusinessDaysBetween(start.Value, elapsedEnd);

    return new SprintPanelPeriodDto(sprint?.Name, start, end, total, Math.Min(elapsed, total));
  }

  /// <summary>Dias uteis inclusivos nas duas pontas, sabado e domingo fora. Feriado
  /// nao entra: exigiria calendario por pais e o erro seria de um dia.</summary>
  private static int BusinessDaysBetween(DateOnly start, DateOnly end)
  {
    var days = 0;
    for (var day = start; day <= end; day = day.AddDays(1))
    {
      if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) days++;
    }
    return days;
  }

  /// <summary>Ritmo por contagem de issues. A leitura por pontos viaja junto, mas
  /// como secundaria: com boa parte da sprint sem estimativa ela cobre so o
  /// pedaco estimado e superestima o avanco.</summary>
  private static SprintPanelPaceDto ResolvePace(
    SprintPanelTallyDto committed, SprintPanelTallyDto done, SprintPanelPeriodDto period)
  {
    var byIssues = Percent(done.IssueCount, committed.IssueCount);
    var byDays = Percent(done.EstimatedDays, committed.EstimatedDays);
    var elapsed = Percent(period.BusinessDaysElapsed, period.BusinessDaysTotal);
    var delta = byIssues - elapsed;

    var health = delta >= 0 ? "onTrack"
      : delta >= LateThresholdPercentagePoints ? "attention"
      : "late";

    return new SprintPanelPaceDto("issues", byIssues, elapsed, delta, health, byDays);
  }

  private static decimal Percent(decimal part, decimal whole)
    => whole <= 0 ? 0 : Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);
}
