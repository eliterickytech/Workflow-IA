namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Classificacao three-way de um item de catalogo entre arquivo, DB e baseline
/// (RIC-63). O baseline e o contentHash da proveniencia do ultimo sync.
/// </summary>
public enum ECatalogDriftKind
{
  /// <summary>Arquivo == DB == baseline. Nada a fazer.</summary>
  Unchanged = 0,

  /// <summary>So o arquivo mudou desde o baseline -> import (arquivo -> DB).</summary>
  FileChanged = 1,

  /// <summary>So o DB mudou desde o baseline -> export (DB -> arquivo).</summary>
  DbChanged = 2,

  /// <summary>Arquivo E DB mudaram -> conflito (exige resolucao explicita).</summary>
  Conflict = 3,

  /// <summary>Existe arquivo sem doc correspondente no DB -> candidato a import novo.</summary>
  NewInFile = 4,

  /// <summary>Existe doc no DB sem arquivo correspondente -> orfao (report).</summary>
  OrphanInDb = 5
}
