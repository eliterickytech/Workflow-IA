using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

public class MongoSettingsTests
{
  [Fact]
  public void SectionNameAndSetters_Work()
  {
    var settings = new MongoSettings
    {
      ConnectionString = "mongodb://localhost:27017",
      DatabaseName = "orchestrator"
    };

    Assert.Equal("MongoDb", MongoSettings.SectionName);
    Assert.Equal("mongodb://localhost:27017", settings.ConnectionString);
    Assert.Equal("orchestrator", settings.DatabaseName);
  }
}
