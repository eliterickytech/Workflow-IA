using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Estrutura completa do banco: cria toda colecao e todo indice que o sistema usa.
///
/// O manifesto vive em <c>Seed/indexes.json</c> no formato nativo do comando
/// <c>createIndexes</c> do MongoDB — a mesma especificacao que <c>getIndexes()</c>
/// devolve, sem tradutor no meio. Nenhuma opcao de indice (unique, sparse,
/// partialFilterExpression, weights, default_language, language_override) se
/// perde numa camada de mapeamento porque nao existe camada de mapeamento.
///
/// Idempotente: colecao que ja existe nao e recriada, e <c>createIndexes</c>
/// com especificacao identica a uma ja aplicada e um no-op no servidor.
/// </summary>
public class M001_Schema : IMigration
{
  public string Version => "1.0.0";
  public string Name => "Estrutura: colecoes e indices";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var manifest = SeedResources.ReadArray("indexes.json");

    var existing = (await (await db.ListCollectionNamesAsync()).ToListAsync())
      .ToHashSet(StringComparer.Ordinal);

    var created = 0;
    var indexed = 0;

    foreach (var entry in manifest.OfType<BsonDocument>())
    {
      var collection = entry["collection"].AsString;

      if (!existing.Contains(collection))
      {
        await db.CreateCollectionAsync(collection);
        created++;
      }

      var indexes = entry["indexes"].AsBsonArray;
      if (indexes.Count == 0) continue;

      var command = new BsonDocument
      {
        { "createIndexes", collection },
        { "indexes", indexes }
      };

      await db.RunCommandAsync<BsonDocument>(command);
      indexed += indexes.Count;
    }

    Console.WriteLine($"  [OK] {manifest.Count} colecoes conferidas ({created} criadas), {indexed} indices garantidos.");
  }

  /// <summary>
  /// Derruba os indices declarados, mas NAO as colecoes. Um rollback que apaga
  /// colecao apaga dado de producao junto — se a intencao for zerar o banco,
  /// isso e operacao de banco, nao de migration.
  /// </summary>
  public async Task DownAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var manifest = SeedResources.ReadArray("indexes.json");

    var existing = (await (await db.ListCollectionNamesAsync()).ToListAsync())
      .ToHashSet(StringComparer.Ordinal);

    foreach (var entry in manifest.OfType<BsonDocument>())
    {
      var collection = entry["collection"].AsString;
      if (!existing.Contains(collection)) continue;

      foreach (var index in entry["indexes"].AsBsonArray.OfType<BsonDocument>())
      {
        try
        {
          await db.GetCollection<BsonDocument>(collection).Indexes.DropOneAsync(index["name"].AsString);
        }
        catch (MongoCommandException)
        {
          Console.WriteLine($"  [SKIP] indice '{index["name"].AsString}' de '{collection}' ja ausente.");
        }
      }
    }
  }
}
