using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

// Valida os defaults (documentados no dominio) e o set das settings de Knowledge.
public class KnowledgeSettingsTests
{
  [Fact]
  public void KnowledgeMemorySettings_HasExpectedDefaults()
  {
    var settings = new RagMemorySettings();

    Assert.Equal("KnowledgeMemory", RagMemorySettings.SectionName);
    Assert.Equal(3, settings.TopKMultiplier);
    Assert.Equal(200, settings.MaxCollectionScan);
    Assert.Equal(3, settings.MaxEvaluatorDocuments);
    Assert.True(settings.EnableEvaluator);
    Assert.Equal(0.58, settings.MinAcceptableScore);
    Assert.Equal(0.55, settings.MinEvaluatorScore);
    Assert.Equal(45, settings.EpisodicFreshnessDays);
  }

  [Fact]
  public void KnowledgeMemorySettings_SettersRoundTrip()
  {
    var settings = new RagMemorySettings
    {
      TopKMultiplier = 5,
      MaxCollectionScan = 10,
      MaxEvaluatorDocuments = 1,
      EnableEvaluator = false,
      MinAcceptableScore = 0.1,
      MinEvaluatorScore = 0.2,
      EpisodicFreshnessDays = 7,
    };

    Assert.Equal(5, settings.TopKMultiplier);
    Assert.Equal(10, settings.MaxCollectionScan);
    Assert.Equal(1, settings.MaxEvaluatorDocuments);
    Assert.False(settings.EnableEvaluator);
    Assert.Equal(0.1, settings.MinAcceptableScore);
    Assert.Equal(0.2, settings.MinEvaluatorScore);
    Assert.Equal(7, settings.EpisodicFreshnessDays);
  }
}
