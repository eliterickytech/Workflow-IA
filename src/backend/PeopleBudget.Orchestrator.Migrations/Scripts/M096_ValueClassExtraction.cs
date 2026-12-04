using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Cadastra a extracao de classes de valor sem sobrescrever personalizacoes do Portal.</summary>
public sealed class M096_ValueClassExtraction : IMigration
{
  public string Version => "1.95.0";
  public string Name => "Classes de valor: extracao CSV no catalogo do Portal";
  public const string ScriptKey = "value-class.classes-de-valor";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var project = await context.Database.GetCollection<BsonDocument>("projects")
      .Find(new BsonDocument("slug", "hr-peoplebudget")).FirstOrDefaultAsync();
    if (project is null) return;
    var definition = BsonDocument.Parse(SeedResources.ReadResourceText("db-script-def:classes-de-valor.json"));
    var legacyResource = typeof(M096_ValueClassExtraction).Assembly.GetManifestResourceNames()
      .Single(name => name.Replace('\\', '/') == "db-script:ValueClass/classes-de-valor.js");
    var now = DateTime.UtcNow;
    var document = M062_DbScripts.Script(project["_id"], ScriptKey, definition["name"].AsString,
      definition["description"].AsString, "ValueClass", true, definition["capabilities"].AsBsonArray,
      definition["environments"].AsBsonArray, definition["parameters"].AsBsonArray,
      new BsonArray(definition["steps"].AsBsonArray.OfType<BsonDocument>().Select(M062_DbScripts.Step)),
      SeedResources.ReadResourceText(legacyResource), now);
    var inserted = await M062_DbScripts.InsertIfMissingAsync(context.Database.GetCollection<BsonDocument>("db_scripts"),
      context.Database.GetCollection<BsonDocument>("db_script_versions"), document, now);
    Console.WriteLine(inserted ? "  [OK] Classes de valor cadastrada para extracao CSV." : "  [OK] Classes de valor ja cadastrada; personalizacoes preservadas.");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar o cadastro, personalizacoes e historico da extracao.");
}
