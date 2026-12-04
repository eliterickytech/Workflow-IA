using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.RAG.Evaluation;

/// <summary>
/// Comparativo objetivo Vetorial x BM25 sobre o conjunto de referencia.
///
/// <para>Roda sincrono, na requisicao, e nao pela fila do <c>RagJobRunner</c>: cada pergunta e
/// um embedding e duas consultas de indice, sem LLM nem reranker (o que torna o
/// <see cref="RagEvaluator"/> lento). As perguntas vao uma por vez de proposito: o resolvedor de
/// escopo grava o projeto no contexto do usuario, que tambem escolhe a chave de embedding, e
/// perguntas de projetos diferentes em paralelo disputariam esse contexto.</para>
///
/// <para>Falha numa pergunta (ex.: escopo nao autorizado) nao derruba a rodada: os dois lados
/// dela contam como indisponiveis, com o motivo, e ficam fora das taxas.</para>
/// </summary>
public class RagRetrievalComparisonEvaluator : IRagRetrievalComparisonEvaluator
{
  private const string Unavailable = "indisponivel";

  private readonly IRagEvalQuestionRepository _questions;
  private readonly IRagEvalCompareRunRepository _runs;
  private readonly IRagRetrievalComparer _comparer;
  private readonly ILogger<RagRetrievalComparisonEvaluator> _logger;

  public RagRetrievalComparisonEvaluator(
    IRagEvalQuestionRepository questions,
    IRagEvalCompareRunRepository runs,
    IRagRetrievalComparer comparer,
    ILogger<RagRetrievalComparisonEvaluator> logger)
  {
    _questions = questions;
    _runs = runs;
    _comparer = comparer;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<RetrievalEvalComparison> RunAsync(int topK = 10, CancellationToken ct = default)
  {
    var questions = await _questions.ListActiveAsync(ct);
    if (questions.Count == 0)
      throw new InvalidOperationException("Nenhuma pergunta ativa em rag_eval_questions: cadastre o conjunto de referencia.");

    var k = Math.Clamp(topK, 5, 20);
    var outcomes = new List<RetrievalEvalQuestionOutcome>(questions.Count);

    foreach (var question in questions)
    {
      ct.ThrowIfCancellationRequested();
      outcomes.Add(await EvaluateAsync(question, k, ct));
    }

    var (vector, bm25) = RetrievalEvalComparisonCalculator.Summarize(outcomes);

    var run = new RagEvalCompareRunDocument
    {
      Id = Guid.NewGuid(),
      RunAt = DateTime.UtcNow,
      TopK = k,
      Questions = questions.Count,
      Vector = ToDocument(vector),
      Bm25 = ToDocument(bm25),
      PerQuestion = outcomes.Select(o => new RagEvalCompareQuestionResult
      {
        QuestionId = o.QuestionId,
        Question = o.Question,
        VectorStatus = o.VectorStatus,
        VectorReason = o.VectorReason,
        VectorRank = o.VectorRank,
        VectorMs = o.VectorMs,
        Bm25Status = o.Bm25Status,
        Bm25Rank = o.Bm25Rank,
        Bm25Ms = o.Bm25Ms,
      }).ToList(),
    };

    await _runs.AddAsync(run, ct);
    return ToModel(run);
  }

  /// <inheritdoc />
  public async Task<RetrievalEvalComparison?> GetLatestAsync(CancellationToken ct = default)
    => await _runs.GetLatestAsync(ct) is { } run ? ToModel(run) : null;

  private async Task<RetrievalEvalQuestionOutcome> EvaluateAsync(
    RagEvalQuestionDocument question, int topK, CancellationToken ct)
  {
    try
    {
      var result = await _comparer.CompareAsync(question.Question, question.ProjectScope, topK, ct);
      return new RetrievalEvalQuestionOutcome(
        question.Id,
        question.Question,
        result.Vector.Status,
        RetrievalEvalComparisonCalculator.RankOf(result.Vector.Hits.Select(h => h.Source).ToList(), question.ExpectedSources),
        result.Vector.ElapsedMs,
        result.Bm25.Status,
        RetrievalEvalComparisonCalculator.RankOf(result.Bm25.Hits.Select(h => h.Source).ToList(), question.ExpectedSources),
        result.Bm25.ElapsedMs,
        result.Vector.Status == Unavailable ? result.Vector.Reason : null);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Comparativo no conjunto de referencia: pergunta {QuestionId} falhou.", question.Id);
      return new RetrievalEvalQuestionOutcome(
        question.Id, question.Question, Unavailable, null, 0, Unavailable, null, 0, ex.Message);
    }
  }

  private static RagEvalCompareMethodTotals ToDocument(RetrievalEvalMethodSummary s)
    => new()
    {
      Method = s.Method,
      Status = s.Status,
      Reason = s.Reason,
      Evaluated = s.Evaluated,
      Unavailable = s.Unavailable,
      HitAt1 = s.HitAt1,
      HitAt3 = s.HitAt3,
      HitAt5 = s.HitAt5,
      Mrr = s.Mrr,
      AvgMs = s.AvgMs,
      ExclusiveWins = s.ExclusiveWins,
    };

  private static RetrievalEvalMethodSummary ToModel(RagEvalCompareMethodTotals t)
    => new(t.Method, t.Status, t.Reason, t.Evaluated, t.Unavailable, t.HitAt1, t.HitAt3, t.HitAt5, t.Mrr, t.AvgMs,
      t.ExclusiveWins);

  private static RetrievalEvalComparison ToModel(RagEvalCompareRunDocument run)
    => new(
      run.Id,
      run.RunAt,
      run.TopK,
      run.Questions,
      ToModel(run.Vector),
      ToModel(run.Bm25),
      run.PerQuestion.Select(q => new RetrievalEvalQuestionOutcome(
        q.QuestionId, q.Question, q.VectorStatus, q.VectorRank, q.VectorMs, q.Bm25Status, q.Bm25Rank, q.Bm25Ms,
        q.VectorReason)).ToList());
}
