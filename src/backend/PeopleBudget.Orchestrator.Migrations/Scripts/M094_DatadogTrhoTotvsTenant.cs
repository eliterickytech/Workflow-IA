using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M094_DatadogTrhoTotvsTenant : IMigration
{
  public string Version => "1.93.0";
  public string Name => "Extracao TRHO: somente acessos do tenant TOTVS no MCP Datadog";
  public const string Instruction = """
    A extracao datadog.relatorio-acessos-trho (DRHOPERACAO-1183) inclui somente acessos do tenant TOTVS.
    O tenantId e o tenantName ficam na definicao do script no banco, aplicados tanto na contagem
    quanto na busca paginada; o CSV nao inclui outros clientes nem eventos sem tenant identificado.
    Use exclusivamente o MCP Datadog do multiagente, com o token pessoal cadastrado no banco.
    Nao use localStorage, cookies, variaveis de ambiente ou chamadas REST diretas. Informe From e To
    com fuso horario; somente PROD, sem tenant MongoDB. Percorra todos os cursores e confira o total
    final antes de publicar o CSV. O campo count pode faltar nas paginas de continuacao.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var project = await context.Database.GetCollection<BsonDocument>("projects")
      .Find(new BsonDocument("slug", "hr-peoplebudget")).FirstOrDefaultAsync();
    if (project is null) return;
    var now = DateTime.UtcNow;
    var definition = BsonDocument.Parse(SeedResources.ReadResourceText("extraction-def:relatorio-acessos-trho.json"));
    var target = definition["steps"][0]["pipeline"].AsBsonDocument;
    var scripts = context.Database.GetCollection<BsonDocument>("db_scripts");
    var script = await scripts.Find(new BsonDocument { { "projectId", project["_id"] }, { "key", M093_DatadogRumAccessExtraction.ScriptKey } }).FirstOrDefaultAsync();
    if (script is not null)
    {
      var changed = false;
      foreach (var step in script["steps"].AsBsonArray.OfType<BsonDocument>().Where(s => s["kind"] == "datadogRumViews"))
      {
        var pipeline = BsonDocument.Parse(step["pipeline"].AsString);
        if (pipeline.GetValue("tenantId", BsonNull.Value) == target["tenantId"]
          && pipeline.GetValue("tenantName", BsonNull.Value) == target["tenantName"]) continue;
        pipeline["tenantId"] = target["tenantId"];
        pipeline["tenantName"] = target["tenantName"];
        step["pipeline"] = pipeline.ToJson();
        changed = true;
      }
      if (changed)
      {
        var previousVersion = script["version"].AsInt32;
        script["version"] = previousVersion + 1;
        script["updatedAt"] = now;
        script["updatedBy"] = M062_DbScripts.Id(M062_DbScripts.SystemUser);
        script["description"] = script["description"].AsString.Replace("todos os tenants", "somente o tenant TOTVS", StringComparison.Ordinal);
        var replaced = await scripts.ReplaceOneAsync(new BsonDocument { { "_id", script["_id"] }, { "version", previousVersion } }, script);
        if (replaced.ModifiedCount != 1) throw new InvalidOperationException("O script Datadog mudou durante a migration; execute novamente.");
        await context.Database.GetCollection<BsonDocument>("db_script_versions").InsertOneAsync(new BsonDocument
        {
          { "_id", M062_DbScripts.Id() }, { "scriptId", script["_id"] }, { "version", script["version"] },
          { "snapshot", script }, { "changedBy", M062_DbScripts.Id(M062_DbScripts.SystemUser) }, { "changedAt", now }
        });
      }
    }
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var scope = Builders<BsonDocument>.Filter.Eq("projectId", project["_id"]) | Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value);
    foreach (var skill in await skills.Find(scope & Builders<BsonDocument>.Filter.In("name", new[] { "execute-scripts-db", "datadog-monitoring" })).ToListAsync())
    {
      var original = skill.GetValue("content", "").AsString;
      var content = original.Replace(M093_DatadogRumAccessExtraction.Instruction, Instruction, StringComparison.Ordinal)
        .Replace("Inclui todos os tenants RUM e acessos sem usuario identificado.", "Inclui somente acessos vinculados ao tenant TOTVS.", StringComparison.Ordinal);
      if (!content.Contains(Instruction, StringComparison.Ordinal)) content = content.TrimEnd() + "\n\n" + Instruction;
      if (content != original) await skills.UpdateOneAsync(new BsonDocument("_id", skill["_id"]), Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now));
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar a restricao de cliente e o historico das extracoes.");
}
