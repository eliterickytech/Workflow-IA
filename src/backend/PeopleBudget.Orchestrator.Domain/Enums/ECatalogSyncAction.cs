namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Acao planejada pelo motor de sync para um item, derivada de
/// (<see cref="ECatalogDriftKind"/> x <see cref="ESyncDirection"/>) (ADR-001, RIC-176).
/// A verdade sobrescreve no Apply; orfaos do lado nao-verdade nunca sao removidos
/// automaticamente — viram <see cref="PendingRemoval"/> ate um prune explicito.
/// </summary>
public enum ECatalogSyncAction
{
  /// <summary>Nada a fazer (item convergido; baseline pode ser adotado).</summary>
  None = 0,

  /// <summary>Arquivo sobrescreve o banco (familia FileToDb).</summary>
  Import = 1,

  /// <summary>Banco sobrescreve o arquivo (familia DbToFile).</summary>
  Export = 2,

  /// <summary>Orfao do lado nao-verdade: remocao pendente, exige prune explicito.</summary>
  PendingRemoval = 3,

  Conflict = 4
}
