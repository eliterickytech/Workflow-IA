using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Aplica as conversoes de <c>Seed/db-script-defs</c> aos scripts que a M062 carregou inativos.
///
/// <para>A chave do script e a mesma da carga (<c>categoria.slug-do-arquivo-legado</c>), entao a
/// conversao cai sobre o registro existente: ganha parametros, passos e competencias, fica ativo e
/// sobe para a v2, com o snapshot em <c>db_script_versions</c>. O mongosh original continua em
/// <c>legacySource</c>.</para>
///
/// <para>So toca registro intacto (inativo, v1, sem passos): script que alguem ja converteu ou
/// editou no Portal e preservado. Banco novo nao passa por aqui com efeito: a M062 ja carrega os
/// convertidos ativos. Idempotente.</para>
/// </summary>
public sealed class M063_ConvertedDbScripts : IMigration
{
  public string Version => "1.62.0";
  public string Name => "Scripts de banco: conversao dos mongosh importados em passos com placeholders";

  private const string ProjectSlug = "hr-peoplebudget";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var project = await db.GetCollection<BsonDocument>("projects").Find(new BsonDocument("slug", ProjectSlug)).FirstOrDefaultAsync();
    if (project is null)
    {
      Console.WriteLine($"  [SKIP] projeto '{ProjectSlug}' nao existe neste banco.");
      return;
    }

    var projectId = project["_id"];
    var scripts = db.GetCollection<BsonDocument>("db_scripts");
    var versions = db.GetCollection<BsonDocument>("db_script_versions");
    var legacy = typeof(M063_ConvertedDbScripts).Assembly.GetManifestResourceNames()
      .Where(r => r.StartsWith("db-script:", StringComparison.Ordinal))
      .ToDictionary(r => r["db-script:".Length..].Replace('\\', '/'), r => r, StringComparer.Ordinal);
    var now = DateTime.UtcNow;
    int converted = 0, inserted = 0, preserved = 0;

    foreach (var resource in typeof(M063_ConvertedDbScripts).Assembly.GetManifestResourceNames()
      .Where(r => r.StartsWith("db-script-def:", StringComparison.Ordinal)).OrderBy(r => r, StringComparer.Ordinal))
    {
      var slug = Path.GetFileNameWithoutExtension(resource["db-script-def:".Length..]);
      var def = BsonDocument.Parse(SeedResources.ReadResourceText(resource));
      var path = def["legacy"].AsString;
      var category = M062_DbScripts.Category(path);
      var key = M062_DbScripts.Truncate($"{M062_DbScripts.CategorySlug(category)}.{slug}", 120);
      var steps = new BsonArray(def["steps"].AsBsonArray.OfType<BsonDocument>().Select(M062_DbScripts.Step));
      var source = legacy.TryGetValue(path, out var legacyResource) ? SeedResources.ReadResourceText(legacyResource) : null;

      var filter = new BsonDocument { { "projectId", projectId }, { "key", key } };
      var current = await scripts.Find(filter).FirstOrDefaultAsync();
      if (current is null)
      {
        var doc = M062_DbScripts.Script(projectId, key, def["name"].AsString, def["description"].AsString, category, true,
          def["capabilities"].AsBsonArray, def["environments"].AsBsonArray, def["parameters"].AsBsonArray, steps, source, now);
        await M062_DbScripts.InsertIfMissingAsync(scripts, versions, doc, now);
        inserted++;
        continue;
      }

      var untouched = !current.GetValue("isActive", false).ToBoolean()
        && current.GetValue("version", 1).ToInt32() == 1
        && current.GetValue("steps", new BsonArray()).AsBsonArray.Count == 0;
      if (!untouched)
      {
        preserved++;
        continue;
      }

      var template = M062_DbScripts.Script(projectId, key, def["name"].AsString, def["description"].AsString, category, true,
        def["capabilities"].AsBsonArray, def["environments"].AsBsonArray, def["parameters"].AsBsonArray, steps,
        current.GetValue("legacySource", BsonNull.Value) is { IsString: true } kept ? kept.AsString : source, now);
      var updated = current.DeepClone().AsBsonDocument;
      foreach (var field in new[] { "name", "description", "isActive", "capabilities", "environments", "parameters", "steps", "legacySource" })
        updated[field] = template[field];
      updated["version"] = 2;
      updated["updatedBy"] = M062_DbScripts.Id(M062_DbScripts.SystemUser);
      updated["updatedAt"] = now;

      await scripts.ReplaceOneAsync(new BsonDocument("_id", current["_id"]), updated);
      await versions.InsertOneAsync(new BsonDocument
      {
        { "_id", M062_DbScripts.Id() }, { "scriptId", current["_id"] }, { "version", 2 }, { "snapshot", updated },
        { "changedBy", M062_DbScripts.Id(M062_DbScripts.SystemUser) }, { "changedAt", now },
      });
      converted++;
    }

    Console.WriteLine($"  [OK] scripts de banco: {converted} convertido(s) e ativado(s), {inserted} novo(s), {preserved} ja editado(s) e preservado(s).");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new InvalidOperationException("Rollback desfaria conversoes possivelmente ja usadas em execucoes; exige plano explicito.");
}
