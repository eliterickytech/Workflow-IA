using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

// RIC-63 T10: classificacao three-way (arquivo x DB x baseline). Nunca overwrite
// silencioso: divergencia dos dois lados = conflito.
public class CatalogDriftClassifierTests
{
  [Fact]
  public void BothAbsent_Unchanged()
    => Assert.Equal(ECatalogDriftKind.Unchanged, CatalogDriftClassifier.Classify(null, null, null));

  [Fact]
  public void FileOnly_NewInFile()
    => Assert.Equal(ECatalogDriftKind.NewInFile, CatalogDriftClassifier.Classify("f", null, null));

  [Fact]
  public void DbOnly_OrphanInDb()
    => Assert.Equal(ECatalogDriftKind.OrphanInDb, CatalogDriftClassifier.Classify(null, "d", null));

  [Fact]
  public void SameContent_Unchanged_RegardlessOfBaseline()
    => Assert.Equal(ECatalogDriftKind.Unchanged, CatalogDriftClassifier.Classify("h", "h", "old"));

  [Fact]
  public void OnlyFileChanged_FileChanged()
    => Assert.Equal(ECatalogDriftKind.FileChanged, CatalogDriftClassifier.Classify("new", "base", "base"));

  [Fact]
  public void OnlyDbChanged_DbChanged()
    => Assert.Equal(ECatalogDriftKind.DbChanged, CatalogDriftClassifier.Classify("base", "new", "base"));

  [Fact]
  public void BothChangedDifferently_Conflict()
    => Assert.Equal(ECatalogDriftKind.Conflict, CatalogDriftClassifier.Classify("fnew", "dnew", "base"));

  [Fact]
  public void NoBaseline_Divergent_Conflict()
    => Assert.Equal(ECatalogDriftKind.Conflict, CatalogDriftClassifier.Classify("f", "d", null));

  [Fact]
  public void NoBaseline_SameContent_Unchanged()
    => Assert.Equal(ECatalogDriftKind.Unchanged, CatalogDriftClassifier.Classify("h", "h", null));
}
