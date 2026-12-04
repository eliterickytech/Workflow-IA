using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Classificacao three-way pura (RIC-63): compara os hashes do arquivo e do DB
/// com o baseline (ultimo sync) para decidir a direcao. Nunca decide overwrite
/// silencioso: quando os dois lados divergiram, e conflito.
/// </summary>
public static class CatalogDriftClassifier
{
  /// <param name="fileHash">Hash canonico do arquivo, ou null se ausente.</param>
  /// <param name="dbHash">Hash canonico do conteudo no DB, ou null se ausente.</param>
  /// <param name="baselineHash">Hash do ultimo sync (proveniencia), ou null se nunca sincronizado.</param>
  public static ECatalogDriftKind Classify(string? fileHash, string? dbHash, string? baselineHash)
  {
    var fileExists = fileHash is not null;
    var dbExists = dbHash is not null;

    if (!fileExists && !dbExists)
      return ECatalogDriftKind.Unchanged;
    if (fileExists && !dbExists)
      return ECatalogDriftKind.NewInFile;
    if (!fileExists && dbExists)
      return ECatalogDriftKind.OrphanInDb;

    if (string.Equals(fileHash, dbHash, StringComparison.Ordinal))
      return ECatalogDriftKind.Unchanged;

    var fileChanged = !string.Equals(fileHash, baselineHash, StringComparison.Ordinal);
    var dbChanged = !string.Equals(dbHash, baselineHash, StringComparison.Ordinal);

    if (fileChanged && !dbChanged)
      return ECatalogDriftKind.FileChanged;
    if (!fileChanged && dbChanged)
      return ECatalogDriftKind.DbChanged;

    return ECatalogDriftKind.Conflict;
  }
}
