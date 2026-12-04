using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Deriva a acao de um item a partir de (drift x direcao da familia) (ADR-001, RIC-176).
/// Substitui os switches copiados que cada familia mantinha: o lado declarado como
/// verdade sobrescreve toda divergencia no Apply; o orfao do lado nao-verdade nunca
/// e removido automaticamente — vira <see cref="ECatalogSyncAction.PendingRemoval"/>
/// ate um prune explicito.
/// </summary>
public static class CatalogSyncActionPlanner
{
  public static ECatalogSyncAction Plan(ECatalogDriftKind kind, ESyncDirection direction)
  {
    if (kind == ECatalogDriftKind.Unchanged)
      return ECatalogSyncAction.None;

    return direction switch
    {
      ESyncDirection.Bidirectional => kind switch
      {
        ECatalogDriftKind.NewInFile or ECatalogDriftKind.FileChanged => ECatalogSyncAction.Import,
        ECatalogDriftKind.OrphanInDb or ECatalogDriftKind.DbChanged => ECatalogSyncAction.Export,
        _ => ECatalogSyncAction.Conflict
      },
      ESyncDirection.FileToDb => kind == ECatalogDriftKind.OrphanInDb
        ? ECatalogSyncAction.PendingRemoval
        : ECatalogSyncAction.Import,
      _ => kind == ECatalogDriftKind.NewInFile
        ? ECatalogSyncAction.PendingRemoval
        : ECatalogSyncAction.Export
    };
  }

  /// <summary>Plano do modo Seed (carga inicial, RIC-191): o arquivo vence toda
  /// divergencia independente da direcao da familia; item sem arquivo nunca e
  /// removido (fica para o fluxo normal Apply/Prune).</summary>
  public static ECatalogSyncAction PlanSeed(ECatalogDriftKind kind, bool fileExists)
  {
    if (kind == ECatalogDriftKind.Unchanged || !fileExists)
      return ECatalogSyncAction.None;
    return ECatalogSyncAction.Import;
  }

  /// <summary>Rotulo persistido em catalog_sync_runs.items[].action e exibido na tela.</summary>
  public static string ToLabel(ECatalogSyncAction action) => action switch
  {
    ECatalogSyncAction.Import => "import",
    ECatalogSyncAction.Export => "export",
    ECatalogSyncAction.PendingRemoval => "pending-removal",
    ECatalogSyncAction.Conflict => "conflict",
    _ => "none"
  };
}
