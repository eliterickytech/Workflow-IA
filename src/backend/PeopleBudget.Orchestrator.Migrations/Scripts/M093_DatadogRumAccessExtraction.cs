using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M093_DatadogRumAccessExtraction : IMigration
{
  public string Version => "1.92.0";
  public string Name => "DRHOPERACAO-1183: extracao de acessos TRHO no catalogo via MCP Datadog";
  public const string ScriptKey = "datadog.relatorio-acessos-trho";
  public const string Instruction = """
    Extracoes Datadog RUM cadastradas em Scripts de Banco usam exclusivamente o MCP datadog do
    multiagente e o token pessoal do usuario cadastrado no banco. Nao use localStorage, cookies,
    console do navegador, variaveis de ambiente, API key compartilhada nem chamadas REST diretas.
    O script datadog.relatorio-acessos-trho corresponde a DRHOPERACAO-1183: informe From e To
    com fuso horario; somente PROD, sem tenant MongoDB, com todos os tenants RUM. O resultado
    tem uma linha por view, inclusive sem usuario. Nunca considere completa uma extracao com
    cursor pendente, lote truncado ou contagem divergente. Use o catalogo do Portal e seu
    historico de execucoes para gerar e baixar o CSV. Nao execute o JavaScript legado do navegador.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var project = await context.Database.GetCollection<BsonDocument>("projects").Find(new BsonDocument("slug", "hr-peoplebudget")).FirstOrDefaultAsync();
    if (project is null) return;
    var now = DateTime.UtcNow;
    var definition = BsonDocument.Parse(SeedResources.ReadResourceText("extraction-def:relatorio-acessos-trho.json"));
    var steps = new BsonArray(definition["steps"].AsBsonArray.OfType<BsonDocument>().Select(M062_DbScripts.Step));
    var document = M062_DbScripts.Script(project["_id"], ScriptKey, definition["name"].AsString,
      definition["description"].AsString, "Datadog", true, definition["capabilities"].AsBsonArray,
      definition["environments"].AsBsonArray, definition["parameters"].AsBsonArray, steps, null, now);
    await M062_DbScripts.InsertIfMissingAsync(context.Database.GetCollection<BsonDocument>("db_scripts"),
      context.Database.GetCollection<BsonDocument>("db_script_versions"), document, now);
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var scope = Builders<BsonDocument>.Filter.Eq("projectId", project["_id"]) | Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value);
    foreach (var original in await skills.Find(scope & Builders<BsonDocument>.Filter.In("name", new[] { "execute-scripts-db", "datadog-monitoring" })).ToListAsync())
    {
      var content = original.GetValue("content", "").AsString;
      if (content.Contains(Instruction, StringComparison.Ordinal)) continue;
      await skills.UpdateOneAsync(new BsonDocument("_id", original["_id"]), Builders<BsonDocument>.Update
        .Set("content", content.TrimEnd() + "\n\n" + Instruction).Set("updatedAt", now));
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar o cadastro, personalizacoes e historico da extracao.");
}
