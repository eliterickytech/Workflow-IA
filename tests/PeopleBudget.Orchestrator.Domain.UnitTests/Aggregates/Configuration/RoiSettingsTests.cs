using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Configuration;

public class RoiSettingsTests
{
  // RoiSettings deixou de ser aggregate (sem Id/factory): virou POCO embutido em
  // ProjectSettings (roi). Testamos apenas propriedades/defaults.
  [Fact]
  public void Defaults_HaveBaseRate()
  {
    var sut = new RoiSettings();

    Assert.Equal(50m, sut.HourlyRateUsd);
    Assert.NotNull(sut.ManualHoursPerWorkflow);
    Assert.Empty(sut.ManualHoursPerWorkflow);
    Assert.NotEqual(default, sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
  }

  [Fact]
  public void Setters_UpdateAllProperties()
  {
    var updatedBy = Guid.NewGuid();

    var sut = new RoiSettings
    {
      HourlyRateUsd = 75m,
      ManualHoursPerWorkflow = new Dictionary<string, decimal> { ["basic"] = 4m, ["sdd-simple"] = 12m },
      UpdatedBy = updatedBy,
    };

    Assert.Equal(75m, sut.HourlyRateUsd);
    Assert.Equal(4m, sut.ManualHoursPerWorkflow["basic"]);
    Assert.Equal(12m, sut.ManualHoursPerWorkflow["sdd-simple"]);
    Assert.Equal(updatedBy, sut.UpdatedBy);
  }
}
