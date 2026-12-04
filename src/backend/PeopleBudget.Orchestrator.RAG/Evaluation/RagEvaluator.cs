using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.RAG.Evaluation;

/// <summary>
/// Golden-set evaluation of the retrieval pipeline (RIC-47): runs every active
/// question through <see cref="IRagRetriever"/>, computes hit@1/3/5 and
/// MRR against the expected sources and persists the run with the effective search
/// path and a configuration snapshot.
///
/// <para>The snapshot carries the rerank settings because runs are compared to each other:
/// four runs with different MRRs and nothing recording WHY would leave the history
/// uninterpretable, which is the same defect as reporting a search path that does not
/// describe the retrieval that produced the numbers.</para>
/// </summary>
public class RagEvaluator : IRagEvaluator
{
  private readonly IRagEvalQuestionRepository _questions;
  private readonly IRagEvalRunRepository _runs;
  private readonly IRagRetriever _retrievalService;
  private readonly IRagDiagnostics _diagnostics;
  private readonly IRagEmbeddingGenerator _embeddingService;
  private readonly RagRankingSettings _rankingSettings;
  private readonly ILogger<RagEvaluator> _logger;

  public RagEvaluator(
    IRagEvalQuestionRepository questions,
    IRagEvalRunRepository runs,
    IRagRetriever retrievalService,
    IRagDiagnostics diagnostics,
    IRagEmbeddingGenerator embeddingService,
    IOptions<RagRankingSettings> rankingSettings,
    ILogger<RagEvaluator> logger)
  {
    _questions = questions;
    _runs = runs;
    _retrievalService = retrievalService;
    _diagnostics = diagnostics;
    _embeddingService = embeddingService;
    _rankingSettings = rankingSettings.Value;
    _logger = logger;
  }

  public async Task<RagEvalRunSummary> RunAsync(
    int topK = 10,
    Action<string>? progress = null,
    CancellationToken ct = default)
  {
    var questions = await _questions.ListActiveAsync(ct);
    if (questions.Count == 0)
      throw new InvalidOperationException(
        "No active questions found in rag_eval_questions. Run migrations M112/M113 first.");

    var effectiveSearchPath = await ResolveEffectiveSearchPathAsync(ct);
    var previousRun = await _runs.GetLatestAsync(ct);

    var perQuestion = new List<RagEvalQuestionRunResult>(questions.Count);
    var outcomes = new List<RagEvalQuestionOutcome>(questions.Count);
    var hitAt1 = 0;
    var hitAt3 = 0;
    var hitAt5 = 0;
    var reciprocalSum = 0.0;

    foreach (var question in questions)
    {
      ct.ThrowIfCancellationRequested();

      var (rank, topSources, searchPath) = await EvaluateQuestionAsync(question, topK, effectiveSearchPath, ct);

      if (rank is not null)
      {
        reciprocalSum += 1.0 / rank.Value;
        if (rank <= 1) hitAt1++;
        if (rank <= 3) hitAt3++;
        if (rank <= 5) hitAt5++;
      }

      perQuestion.Add(new RagEvalQuestionRunResult
      {
        QuestionId = question.Id,
        Rank = rank,
        TopSources = topSources,
        SearchPath = searchPath
      });

      outcomes.Add(new RagEvalQuestionOutcome(question.Id, question.Question, rank, topSources, searchPath));
      progress?.Invoke(FormatProgressLine(question, rank, topSources));
    }

    var mrr = reciprocalSum / questions.Count;
    var gitSha = await GitCommandHelper.TryGetHeadCommitShaAsync(Directory.GetCurrentDirectory(), ct);

    var run = new RagEvalRunDocument
    {
      Id = Guid.NewGuid(),
      RunAt = DateTime.UtcNow,
      GitSha = gitSha,
      ConfigSnapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
      {
        ["topK"] = topK.ToString(),
        ["embeddingDimensions"] = _embeddingService.ExpectedDimensions.ToString(),
        ["effectiveSearchPath"] = effectiveSearchPath,
        ["rerankEnabled"] = _rankingSettings.RerankEnabled.ToString(),
        ["rerankCandidatePool"] = _rankingSettings.RerankCandidatePool.ToString()
      },
      Totals = new RagEvalRunTotals
      {
        Questions = questions.Count,
        HitAt1 = hitAt1,
        HitAt3 = hitAt3,
        HitAt5 = hitAt5,
        Mrr = mrr
      },
      PerQuestion = perQuestion
    };

    await _runs.AddAsync(run, ct);

    double? previousMrr = previousRun?.Totals.Mrr;
    double? deltaPercent = previousMrr is > 0
      ? (mrr - previousMrr.Value) / previousMrr.Value * 100.0
      : null;
    var regression = deltaPercent is < -5.0;

    if (regression)
      _logger.LogWarning(
        "RAG eval regression: MRR dropped {DeltaPercent:0.0}% against the previous run ({PreviousMrr:0.000} -> {Mrr:0.000}).",
        deltaPercent,
        previousMrr,
        mrr);

    return new RagEvalRunSummary(
      run.Id,
      run.RunAt,
      gitSha,
      ConsolidateSearchPath(perQuestion, effectiveSearchPath),
      questions.Count,
      hitAt1,
      hitAt3,
      hitAt5,
      mrr,
      previousMrr,
      deltaPercent,
      regression,
      outcomes);
  }

  /// <summary>
  /// Evaluates a single question: retrieves topK results and finds the 1-based rank of
  /// the first result whose source matches any expected source (contains/endsWith,
  /// case-insensitive, normalized slashes).
  /// </summary>
  /// <param name="question">Golden-set question.</param>
  /// <param name="topK">Number of results to retrieve.</param>
  /// <param name="fallbackSearchPath">Run-level effective search path.</param>
  /// <param name="ct">Cancellation token.</param>
  private async Task<(int? Rank, List<string> TopSources, string SearchPath)> EvaluateQuestionAsync(
    RagEvalQuestionDocument question,
    int topK,
    string fallbackSearchPath,
    CancellationToken ct)
  {
    IReadOnlyList<KnowledgeSearchResult> results;
    try
    {
      results = await _retrievalService.SearchAsync(
        new KnowledgeSearchRequest(
          question.Question,
          question.ProjectScope,
          null,
          topK,
          MapLane(question.Lane)),
        ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "RAG eval question {QuestionId} failed to retrieve results.", question.Id);
      return (null, new List<string>(), fallbackSearchPath);
    }

    var topSources = results.Select(result => result.Source ?? string.Empty).ToList();
    int? rank = null;

    for (var index = 0; index < results.Count; index++)
    {
      if (MatchesExpectedSource(results[index], question.ExpectedSources))
      {
        rank = index + 1;
        break;
      }
    }

    var searchPath = results.Count > 0 &&
                     results[0].Metadata is not null &&
                     results[0].Metadata!.TryGetValue("searchType", out var searchType) &&
                     !string.IsNullOrWhiteSpace(searchType)
      ? searchType
      : fallbackSearchPath;

    return (rank, topSources, searchPath);
  }

  private static bool MatchesExpectedSource(
    KnowledgeSearchResult result,
    IReadOnlyCollection<string> expectedSources)
  {
    var candidates = new List<string> { Normalize(result.Source) };
    if (result.Metadata is not null &&
        result.Metadata.TryGetValue("relativePath", out var relativePath) &&
        !string.IsNullOrWhiteSpace(relativePath))
      candidates.Add(Normalize(relativePath));

    foreach (var expected in expectedSources)
    {
      var normalizedExpected = Normalize(expected);
      if (normalizedExpected.Length == 0)
        continue;

      if (candidates.Any(candidate =>
            candidate.Contains(normalizedExpected, StringComparison.OrdinalIgnoreCase) ||
            candidate.EndsWith(normalizedExpected, StringComparison.OrdinalIgnoreCase)))
        return true;
    }

    return false;
  }

  private static string Normalize(string? value)
    => (value ?? string.Empty).Replace('\\', '/').Trim();

  private static ERAGDocumentType? MapLane(string? lane)
    => lane?.Trim().ToLowerInvariant() switch
    {
      "documentation" or "docs" => ERAGDocumentType.Documentation,
      "memory" => ERAGDocumentType.Memory,
      _ => null
    };

  /// <summary>
  /// Resolves the effective search path from the environment audit (rag-audit). Falls
  /// back to "unknown" when the audit cannot run.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  private async Task<string> ResolveEffectiveSearchPathAsync(CancellationToken ct)
  {
    try
    {
      var audit = await _diagnostics.AuditEmbeddingsAsync(ct);
      return string.IsNullOrWhiteSpace(audit.Environment?.EffectiveSearchPath)
        ? "unknown"
        : audit.Environment!.EffectiveSearchPath;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogDebug(ex, "RAG eval could not resolve the effective search path from the audit.");
      return "unknown";
    }
  }

  private static string FormatProgressLine(
    RagEvalQuestionDocument question,
    int? rank,
    IReadOnlyList<string> topSources)
  {
    var text = question.Question.Length <= 70 ? question.Question : $"{question.Question[..67]}...";
    var status = rank is null ? "MISS" : $"rank={rank}";
    var topSource = topSources.Count > 0 ? topSources[0] : "-";
    return $"[{status}] {text} (top: {topSource})";
  }

  /// <summary>
  /// Consolidates the run-level search path from what the questions actually observed, falling
  /// back to the environment audit only when no question reported a path.
  ///
  /// <para>The audit alone is not trustworthy here: it reports <c>regexFallback</c> whenever it
  /// cannot resolve an embedding connection in its own context, which happens on the CLI even
  /// when every query ran through the hybrid path. Reporting the audit verdict made the run
  /// summary claim a degraded path while the questions were all served by
  /// <c>atlas-hybrid</c> — and comparing two runs by a label that does not describe the
  /// retrieval that produced the numbers is worse than having no label.</para>
  /// </summary>
  /// <param name="perQuestion">Per-question results carrying the observed path.</param>
  /// <param name="auditPath">Verdict from the environment audit, used as fallback.</param>
  /// <returns>The dominant observed path, or the audit verdict when nothing was observed.</returns>
  private static string ConsolidateSearchPath(
    IReadOnlyCollection<RagEvalQuestionRunResult> perQuestion,
    string auditPath)
  {
    var observed = perQuestion
      .Select(result => result.SearchPath)
      .Where(path => !string.IsNullOrWhiteSpace(path))
      .GroupBy(path => path, StringComparer.Ordinal)
      .OrderByDescending(group => group.Count())
      .ToList();

    if (observed.Count == 0)
      return auditPath;

    return observed.Count == 1
      ? observed[0].Key
      : string.Join(
          ", ",
          observed.Select(group => $"{group.Key} ({group.Count()})"));
  }
}
