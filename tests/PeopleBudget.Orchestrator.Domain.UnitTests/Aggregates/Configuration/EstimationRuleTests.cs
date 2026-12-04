using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Configuration;

public class EstimationRuleTests
{
  // EstimationRule deixou de ser aggregate (sem Id/factory): virou POCO embutido
  // em ProjectSettings (rule.estimation). Testamos apenas propriedades/defaults.
  [Fact]
  public void Defaults_AreDaysBased()
  {
    var sut = new EstimationRule();

    Assert.Equal("days", sut.Unit);
    Assert.Equal(8m, sut.HoursPerPoint);
    Assert.Equal(1m, sut.DaysPerPoint);
    Assert.NotEqual(default, sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
  }

  [Fact]
  public void Setters_UpdateAllProperties()
  {
    var updatedBy = Guid.NewGuid();
    var updatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    var sut = new EstimationRule
    {
      Unit = "hours",
      HoursPerPoint = 6m,
      DaysPerPoint = 2m,
      UpdatedAt = updatedAt,
      UpdatedBy = updatedBy,
    };

    Assert.Equal("hours", sut.Unit);
    Assert.Equal(6m, sut.HoursPerPoint);
    Assert.Equal(2m, sut.DaysPerPoint);
    Assert.Equal(updatedAt, sut.UpdatedAt);
    Assert.Equal(updatedBy, sut.UpdatedBy);
  }
}
