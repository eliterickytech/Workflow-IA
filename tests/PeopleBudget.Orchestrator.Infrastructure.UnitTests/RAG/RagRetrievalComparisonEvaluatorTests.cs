using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>Comparativo objetivo Vetorial x BM25 no conjunto de referencia: calculo e rodada.</summary>
public class RagRetrievalComparisonEvaluatorTests
{
  private static RetrievalEvalQuestionOutcome Q(string vStatus, int? vRank, int vMs, string bStatus, int? bRank, int bMs,
    string? reason = null)
    => new(Guid.NewGuid(), "p", vStatus, vRank, vMs, bStatus, bRank, bMs, reason);

  [Fact]
  public void Calculo_HitsMrrTempoEVitoriasExclusivas()
  {
    var (vector, bm25) = RetrievalEvalComparisonCalculator.Summarize(
    [
      Q("ok", 1, 100, "ok", 4, 20),
      Q("ok", 2, 200, "sem-resultado", null, 30),
      Q("ok", null, 300, "ok", 1, 40),
      Q("sem-resultado", null, 400, "ok", 6, 50),
    ]);

    Assert.Equal(("ok", 4, 1, 2, 2), (vector.Status, vector.Evaluated, vector.HitAt1, vector.HitAt3, vector.HitAt5));
    Assert.Equal(0.375, vector.Mrr);
    Assert.Equal(250, vector.AvgMs);
    Assert.Equal(1, vector.ExclusiveWins);
    Assert.Equal((1, 1, 2), (bm25.HitAt1, bm25.HitAt3, bm25.HitAt5));
    Assert.Equal(Math.Round((0.25 + 1 + 1.0 / 6) / 4, 4), bm25.Mrr);
    Assert.Equal(2, bm25.ExclusiveWins);
  }

  [Fact]
  public void Calculo_VetorialIndisponivelEmTodas_SemNumeroInventado()
  {
    var (vector, bm25) = RetrievalEvalComparisonCalculator.Summarize(
    [
      Q("indisponivel", null, 2, "ok", 1, 20, "Sem chave de embedding"),
      Q("indisponivel", null, 1, "ok", null, 30, "Sem chave de embedding"),
    ]);

    Assert.Equal("indisponivel", vector.Status);
    Assert.Equal("Sem chave de embedding", vector.Reason);
    Assert.Equal(2, vector.Unavailable);
    Assert.Null(vector.HitAt1);
    Assert.Null(vector.Mrr);
    Assert.Null(vector.AvgMs);
    Assert.Equal("ok", bm25.Status);
    Assert.Equal(0.5, bm25.Mrr);
    Assert.Null(bm25.ExclusiveWins);
  }

  [Fact]
  public void Calculo_IndisponivelParcial_FicaForaDasTaxas()
  {
    var (vector, _) = RetrievalEvalComparisonCalculator.Summarize(
    [
      Q("ok", 1, 100, "ok", null, 20),
      Q("indisponivel", null, 0, "ok", 1, 20, "Acervo sem vetor"),
    ]);

    Assert.Equal(1, vector.Evaluated);
    Assert.Equal(1, vector.Unavailable);
    Assert.Equal(1.0, vector.Mrr);
    Assert.Equal(1, vector.ExclusiveWins);
    Assert.NotNull(vector.Reason);
  }

  [Fact]
  public void RankOf_UsaContemSemCaixaComBarrasNormalizadas()
  {
    Assert.Equal(2, RetrievalEvalComparisonCalculator.RankOf(
      ["docs/x.md", "C:\\repo\\Docs\\Ciclo\\Regras.md"], ["docs/ciclo/regras.md"]));
    Assert.Null(RetrievalEvalComparisonCalculator.RankOf(["docs/x.md"], ["docs/y.md"]));
  }

  [Fact]
  public async Task Rodada_UsaOComparadorEGravaNaColecaoPropria()
  {
    var questions = Substitute.For<IRagEvalQuestionRepository>();
    var runs = Substitute.For<IRagEvalCompareRunRepository>();
    var comparer = Substitute.For<IRagRetrievalComparer>();
    questions.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(new List<RagEvalQuestionDocument>
    {
      new() { Id = Guid.NewGuid(), Question = "q1", ExpectedSources = ["docs/a.md"], ProjectScope = ["workflowai"], Active = true },
    });
    comparer.CompareAsync("q1", Arg.Any<IReadOnlyCollection<string>?>(), 10, Arg.Any<CancellationToken>())
      .Returns(new RetrievalComparisonResult(
        new RetrievalSideResult("vector", "indisponivel", "Sem chave de embedding", 1, []),
        new RetrievalSideResult("bm25", "ok", null, 25, [new KeywordKnowledgeHit("a", "docs/a.md", "t", "bm25", 3)]),
        new RetrievalComparisonMetrics(0, 0, null, null)));

    var evaluator = new RagRetrievalComparisonEvaluator(questions, runs, comparer,
      NullLogger<RagRetrievalComparisonEvaluator>.Instance);

    var run = await evaluator.RunAsync(10);

    Assert.Equal("indisponivel", run.Vector.Status);
    Assert.Equal(1, run.Bm25.HitAt1);
    await runs.Received(1).AddAsync(
      Arg.Is<RagEvalCompareRunDocument>(d => d.Mode == "compare-vector-bm25" && d.Questions == 1 && d.Bm25.Mrr == 1.0),
      Arg.Any<CancellationToken>());
  }
}
