using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-176 (ADR-001): a acao e derivada de (drift x direcao declarada). A verdade
/// sobrescreve toda divergencia; o orfao do lado nao-verdade nunca e removido
/// automaticamente (PendingRemoval, prune explicito).
/// </summary>
public class CatalogSyncActionPlannerTests
{
  [Theory]
  [InlineData(ECatalogDriftKind.Unchanged, ECatalogSyncAction.None)]
  [InlineData(ECatalogDriftKind.FileChanged, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.DbChanged, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.Conflict, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.NewInFile, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.OrphanInDb, ECatalogSyncAction.PendingRemoval)]
  public void FileToDb_TruthIsFile(ECatalogDriftKind kind, ECatalogSyncAction expected)
    => Assert.Equal(expected, CatalogSyncActionPlanner.Plan(kind, ESyncDirection.FileToDb));

  [Theory]
  [InlineData(ECatalogDriftKind.Unchanged, ECatalogSyncAction.None)]
  [InlineData(ECatalogDriftKind.FileChanged, ECatalogSyncAction.Export)]
  [InlineData(ECatalogDriftKind.DbChanged, ECatalogSyncAction.Export)]
  [InlineData(ECatalogDriftKind.Conflict, ECatalogSyncAction.Export)]
  [InlineData(ECatalogDriftKind.OrphanInDb, ECatalogSyncAction.Export)]
  [InlineData(ECatalogDriftKind.NewInFile, ECatalogSyncAction.PendingRemoval)]
  public void DbToFile_TruthIsDb(ECatalogDriftKind kind, ECatalogSyncAction expected)
    => Assert.Equal(expected, CatalogSyncActionPlanner.Plan(kind, ESyncDirection.DbToFile));

  [Theory]
  [InlineData(ECatalogDriftKind.Unchanged, true, ECatalogSyncAction.None)]
  [InlineData(ECatalogDriftKind.NewInFile, true, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.FileChanged, true, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.DbChanged, true, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.Conflict, true, ECatalogSyncAction.Import)]
  [InlineData(ECatalogDriftKind.OrphanInDb, false, ECatalogSyncAction.None)]
  public void Seed_FileWinsEveryDirection_NeverRemoves(ECatalogDriftKind kind, bool fileExists, ECatalogSyncAction expected)
    => Assert.Equal(expected, CatalogSyncActionPlanner.PlanSeed(kind, fileExists));

  [Theory]
  [InlineData(ECatalogSyncAction.None, "none")]
  [InlineData(ECatalogSyncAction.Import, "import")]
  [InlineData(ECatalogSyncAction.Export, "export")]
  [InlineData(ECatalogSyncAction.PendingRemoval, "pending-removal")]
  public void ToLabel_MapsAllActions(ECatalogSyncAction action, string expected)
    => Assert.Equal(expected, CatalogSyncActionPlanner.ToLabel(action));
}
