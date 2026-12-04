using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>
/// Summary of a golden-set evaluation run.
/// </summary>
/// <param name="RunId">Identifier of the persisted run.</param>
/// <param name="RunAt">UTC timestamp of the run.</param>
/// <param name="GitSha">HEAD commit of the instructions repository, when resolvable.</param>
/// <param name="SearchPath">Effective search path reported by the environment audit.</param>
/// <param name="Questions">Number of evaluated questions.</param>
/// <param name="HitAt1">Questions whose first expected source ranked first.</param>
/// <param name="HitAt3">Questions whose first expected source ranked within top 3.</param>
/// <param name="HitAt5">Questions whose first expected source ranked within top 5.</param>
/// <param name="Mrr">Mean reciprocal rank across all questions.</param>
/// <param name="PreviousMrr">MRR of the previous persisted run, when available.</param>
/// <param name="MrrDeltaPercent">Relative MRR variation against the previous run.</param>
/// <param name="RegressionAlert">True when the MRR dropped more than 5% against the previous run.</param>
/// <param name="PerQuestion">Per-question outcome.</param>
public record RagEvalRunSummary(
  Guid RunId,
  DateTime RunAt,
  string? GitSha,
  string SearchPath,
  int Questions,
  int HitAt1,
  int HitAt3,
  int HitAt5,
  double Mrr,
  double? PreviousMrr,
  double? MrrDeltaPercent,
  bool RegressionAlert,
  IReadOnlyList<RagEvalQuestionOutcome> PerQuestion);

/// <summary>
/// Outcome of a single golden-set question.
/// </summary>
/// <param name="QuestionId">Question identifier.</param>
/// <param name="Question">Question text.</param>
/// <param name="Rank">1-based rank of the first expected source, or null when missed.</param>
/// <param name="TopSources">Sources of the retrieved results, in rank order.</param>
/// <param name="SearchPath">Search path observed for the question.</param>
public record RagEvalQuestionOutcome(
  Guid QuestionId,
  string Question,
  int? Rank,
  IReadOnlyList<string> TopSources,
  string SearchPath);
