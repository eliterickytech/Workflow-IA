using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M107_RetireProjectConfig : IMigration
{
  public string Version => "1.106.0";
  public string Name => "Remove a configuracao local de projeto do catalogo";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var files = context.Database.GetCollection<BsonDocument>("catalog_files");
    await files.DeleteManyAsync(Builders<BsonDocument>.Filter.Regex("name",
      new BsonRegularExpression(@"^(?:(?!_|hooks/)[^/]+/)?config\.json$", "i")));
    await UpdateToolsReadmeAsync(files);

    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var filter = Builders<BsonDocument>.Filter;
    const string oldPrefix = "_shared/templates/hooks/config_json_validator/";
    const string oldAgent = oldPrefix + "warn-agent-trio.md";
    const string newAgent = "_shared/templates/hooks/agent_definition_validator/warn-agent-trio.md";
    if (!await templates.Find(filter.Eq("name", newAgent)).AnyAsync())
    {
      var now = DateTime.UtcNow;
      var old = await templates.Find(filter.Eq("name", oldAgent)).FirstOrDefaultAsync();
      var content = old?.GetValue("content", BsonNull.Value) is BsonString text
        ? text.Value.Replace("config_json_validator", "agent_definition_validator", StringComparison.Ordinal)
        : SeedResources.ReadResourceText("hook-template:agent_definition_validator/warn-agent-trio.md");
      var actor = new BsonBinaryData(Guid.Parse("22222222-2222-2222-2222-222222222222"), GuidRepresentation.CSharpLegacy);
      await templates.UpdateOneAsync(filter.Eq("name", newAgent),
        Builders<BsonDocument>.Update.SetOnInsert("_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy))
          .SetOnInsert("displayName", newAgent).SetOnInsert("content", content).SetOnInsert("version", "v1")
          .SetOnInsert("description", "Aviso de instrucoes ou guardrails ausentes para a definicao do agente.")
          .SetOnInsert("groupBy", "file-template").SetOnInsert("tooltip", "")
          .SetOnInsert("createdBy", actor).SetOnInsert("createdAt", now).SetOnInsert("updatedAt", now)
          .SetOnInsert("isActive", true).SetOnInsert("projectId", BsonNull.Value).SetOnInsert("provenance", BsonNull.Value),
        new UpdateOptions { IsUpsert = true });
    }

    await templates.DeleteManyAsync(filter.In("name", new[] { oldAgent, oldPrefix + "warn-config-problems.md" }));
  }

  private static async Task UpdateToolsReadmeAsync(IMongoCollection<BsonDocument> files)
  {
    var filter = Builders<BsonDocument>.Filter.Eq("name", "_shared/tools/README.md");
    var document = await files.Find(filter).FirstOrDefaultAsync();
    if (document?.GetValue("content", BsonNull.Value) is not BsonString old)
      return;

    const string replacement = """
      Config de tracking vem de variaveis de ambiente. Use `PEOPLEBUDGET_ENV` (local, hml ou prod)
      e `PEOPLEBUDGET_BASE_URL` para substituir a URL da API.

      As tools usam a sessao injetada pelo Portal ou a credencial do harness protegida
      no perfil local do usuario, por ambiente, conta e projeto.


      """;
    var content = Regex.Replace(old.Value,
      @"(?ms)^Config de tracking vem de \*\*variaveis de ambiente\*\*[^\r\n]*\r?\n.*?(?=^## Inventario)",
      replacement);
    if (content != old.Value)
    {
      await files.UpdateOneAsync(filter & Builders<BsonDocument>.Filter.Eq("content", old),
        Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("O cadastro dos caminhos e as credenciais locais substituem a configuracao removida.");
}
