using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Services.MongoReview;

namespace PeopleBudget.Orchestrator.Application.UnitTests.MongoReview;

/// <summary>Trabalho do explain antes/depois: documentos, chaves, estagio e comparabilidade por nReturned.</summary>
public class MongoWorkComparisonTests
{
  private static readonly DateTime T0 = new(2026, 10, 29, 12, 0, 0, DateTimeKind.Utc);

  private static MongoReadCapture Capture(MongoExplainWork? work, DateTime at, double ms = 50) => new(
    Guid.NewGuid(), Guid.NewGuid(), "employee-active", "dev", "tenant-test", "Employee", "active-first-page",
    "{}", at, Enumerable.Repeat(ms, 9).ToArray(), ms, "same-results", 20, 1000, true, Work: work);

  [Fact]
  public void CollectionScanToIndexScan_ReducesDocsAndRecordsStageChange()
  {
    var before = Capture(new(10000, 0, 20, "COLLSCAN", null), T0);
    var after = Capture(new(20, 20, 20, "IXSCAN", "ix_active"), T0.AddMinutes(5));

    var work = MongoReviewMetrics.Compare(before, after).Work!;

    Assert.True(work.Comparable);
    Assert.Equal(99.8, work.DocsReductionPercent);
    Assert.Null(work.KeysReductionPercent);
    Assert.Equal(("COLLSCAN", "IXSCAN", "ix_active"), (work.StageBefore, work.StageAfter, work.IndexAfter));
    Assert.True(work.LeftCollectionScan);
    Assert.True(work.Proven);
  }

  [Fact]
  public void BetterIndex_ReducesKeysAndDocs()
  {
    var before = Capture(new(400, 400, 20, "IXSCAN", "ix_company"), T0);
    var after = Capture(new(20, 25, 20, "IXSCAN", "ix_company_active"), T0.AddMinutes(5));

    var work = MongoReviewMetrics.CompareWork(before, after);

    Assert.True(work.Comparable);
    Assert.Equal(95, work.DocsReductionPercent);
    Assert.Equal(93.75, work.KeysReductionPercent);
    Assert.False(work.LeftCollectionScan);
    Assert.True(work.Proven);
  }

  [Fact]
  public void WorkComparisonSurvivesLatencyNoise()
  {
    var before = Capture(new(5000, 0, 20, "COLLSCAN", null), T0) with { SamplesMs = [30, 50, 80, 20, 60, 40, 90, 10, 50] };
    var after = Capture(new(20, 20, 20, "IXSCAN", "ix"), T0.AddMinutes(1), 48);

    var comparison = MongoReviewMetrics.Compare(before, after);

    Assert.Null(comparison.GainPercent);
    Assert.True(comparison.Work!.Comparable);
    Assert.Null(comparison.ProductionGain);
  }

  [Theory]
  [InlineData("returned")]
  [InlineData("environment")]
  [InlineData("scenario")]
  [InlineData("no-explain")]
  [InlineData("order")]
  public void NotComparable_WithoutReductions(string difference)
  {
    var before = Capture(new(1000, 0, 20, "COLLSCAN", null), T0);
    var after = Capture(new(20, 20, 20, "IXSCAN", "ix"), T0.AddMinutes(5));
    after = difference switch
    {
      "returned" => after with { Work = after.Work! with { Returned = 19 } },
      "environment" => after with { Environment = "prod" },
      "scenario" => after with { Scenario = "outro" },
      "no-explain" => after with { Work = null },
      _ => after with { CapturedAt = T0.AddMinutes(-1) },
    };

    var work = MongoReviewMetrics.CompareWork(before, after);

    Assert.False(work.Comparable);
    Assert.Null(work.DocsReductionPercent);
    Assert.False(work.Proven);
    if (difference == "returned") Assert.Contains("nReturned", work.Reason);
  }

  [Fact]
  public void MoreDocsExaminedIsARegressionNotHidden()
  {
    var before = Capture(new(20, 20, 20, "IXSCAN", "ix"), T0);
    var after = Capture(new(1000, 0, 20, "COLLSCAN", null), T0.AddMinutes(1));

    var work = MongoReviewMetrics.CompareWork(before, after);

    Assert.Equal(-4900, work.DocsReductionPercent);
    Assert.False(work.Proven);
  }
}
