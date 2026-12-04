using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove de <c>catalog_files</c> os <c>config.json</c> de projeto cujo prefixo nao bate com o
/// slug de nenhum projeto cadastrado.
///
/// O nome do item e <c>&lt;slug&gt;/config.json</c> e o slug e minusculo; um registro com a caixa
/// antiga do projeto (ex.: <c>AppMeuRH/config.json</c>) nunca casa com a area <c>.ai/appmeurh/</c>
/// do disco, entao fica para sempre como "orfao no banco" na Sincronizacao de Catalogo e e
/// exportado como arquivo morto a cada Apply. O <c>config.json</c> de cada projeto e gerado a
/// partir dos aggregates pela projecao de ambiente; o registro antigo nao tem leitor.
///
/// Idempotente: so apaga o que nao corresponde a slug existente.
/// </summary>
public class M010_DropStaleCatalogConfigFiles : IMigration
{
  public string Version => "1.9.0";
  public string Name => "Catalogo: remove config.json de projeto com prefixo sem slug correspondente";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var slugs = (await db.GetCollection<BsonDocument>("projects")
        .Find(FilterDefinition<BsonDocument>.Empty)
        .Project(Builders<BsonDocument>.Projection.Include("slug"))
        .ToListAsync())
      .Select(p => p.GetValue("slug", BsonNull.Value).ToString() ?? string.Empty)
      .Where(s => s.Length > 0)
      .ToHashSet(StringComparer.Ordinal);

    var files = db.GetCollection<BsonDocument>("catalog_files");
    var configs = await files
      .Find(Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression("^[^/]+/config\\.json$")))
      .Project(Builders<BsonDocument>.Projection.Include("name"))
      .ToListAsync();

    var removed = 0;
    foreach (var doc in configs)
    {
      var name = doc["name"].AsString;
      var prefix = name[..name.IndexOf('/')];
      if (slugs.Contains(prefix))
        continue;

      await files.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", doc["_id"]));
      removed++;
      Console.WriteLine($"  [OK] '{name}' removido: nenhum projeto com slug '{prefix}'.");
    }

    if (removed == 0)
      Console.WriteLine("  [SKIP] nenhum config.json com prefixo sem slug.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] registros removidos nao sao recriados; o config.json e gerado pela projecao de ambiente.");
    return Task.CompletedTask;
  }
}
