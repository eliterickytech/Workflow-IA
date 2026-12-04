using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Services.MongoReview;

namespace PeopleBudget.Orchestrator.Application.UnitTests.MongoReview;

public class MongoReviewMetricsTests
{
  [Fact]
  public void FingerprintSeparatesRepositoriesEvenWhenHeadAndIndexAreIdentical()
  {
    var first = Shared.Git.MongoReviewFingerprint.Compute("head", "RIC-282", "index", "https://example.test/repo-one");
    var second = Shared.Git.MongoReviewFingerprint.Compute("head", "RIC-282", "index", "https://example.test/repo-two");
    Assert.NotEqual(first, second);
    Assert.Equal("Workflow", MongoReviewRepository.Key(".", "Workflow"));
  }
  private static MongoReadCapture Capture(double milliseconds, DateTime time) => new(
    Guid.NewGuid(), Guid.NewGuid(), "employee-active", "dev", "tenant-test", "Employee", "active-first-page",
    "{}", time, Enumerable.Repeat(milliseconds, 9).ToArray(), milliseconds, "same-results", 20, 1000, true);

  [Theory]
  [InlineData(100, 25, 75)]
  [InlineData(100, 150, -50)]
  [InlineData(100, 100, 0)]
  public void CalculatesReductionWithoutHidingRegressions(double beforeMs, double afterMs, double expected)
  {
    var before = Capture(beforeMs, DateTime.UtcNow.AddMinutes(-1));
    var after = Capture(afterMs, DateTime.UtcNow);
    var result = MongoReviewMetrics.Compare(before, after);
    Assert.True(result.Comparable);
    Assert.Equal(expected, result.GainPercent);
  }

  [Theory]
  [InlineData("tenant")]
  [InlineData("environment")]
  [InlineData("scenario")]
  [InlineData("limit")]
  [InlineData("results")]
  [InlineData("count")]
  [InlineData("unstable")]
  [InlineData("samples")]
  [InlineData("expired")]
  [InlineData("order")]
  [InlineData("empty")]
  [InlineData("zero-baseline")]
  public void RefusesAnUnsupportedPercentage(string difference)
  {
    var before = Capture(100, DateTime.UtcNow.AddMinutes(-1));
    var after = Capture(25, DateTime.UtcNow);
    after = difference switch
    {
      "tenant" => after with { Tenant = "another" },
      "environment" => after with { Environment = "prod" },
      "scenario" => after with { Scenario = "another" },
      "limit" => after with { Limit = 100 },
      "results" => after with { ResultDigest = "changed" },
      "count" => after with { CollectionCount = 1001 },
      "unstable" => after with { Stable = false },
      "samples" => after with { SamplesMs = [25] },
      "expired" => after with { CapturedAt = before.CapturedAt.AddHours(25) },
      "order" => after with { CapturedAt = before.CapturedAt.AddMinutes(-1) },
      _ => after
    };
    if (difference == "empty") { before = before with { ReturnedCount = 0 }; after = after with { ReturnedCount = 0 }; }
    if (difference == "zero-baseline") before = before with { MedianMs = 0 };
    var result = MongoReviewMetrics.Compare(before, after);
    Assert.False(result.Comparable);
    Assert.Null(result.GainPercent);
  }

  [Fact]
  public void VariationLargerThanTheImprovementIsInconclusive()
  {
    var before = Capture(100, DateTime.UtcNow.AddMinutes(-1)) with { SamplesMs = [80, 90, 95, 100, 100, 105, 110, 120, 130] };
    var after = Capture(95, DateTime.UtcNow);
    Assert.Null(MongoReviewMetrics.Compare(before, after).GainPercent);
  }

  [Fact]
  public void MedianResistsAnOutlierAndRejectsNonFiniteSamples()
  {
    Assert.Equal(11, MongoReviewMetrics.Median([10, 11, 10000]));
    Assert.Equal(10.5, MongoReviewMetrics.Median([10, 11]));
    Assert.Throws<ArgumentException>(() => MongoReviewMetrics.Median([double.NaN]));
  }
}
