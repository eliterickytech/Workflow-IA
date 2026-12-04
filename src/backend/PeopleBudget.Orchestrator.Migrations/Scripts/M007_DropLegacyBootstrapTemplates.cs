using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove de <c>prompt_templates</c> os documentos com <c>groupBy = "bootstrap"</c>
/// (<c>AGENTS.md</c>, <c>CLAUDE.md</c>, <c>GEMINI.md</c>, <c>copilot-instructions.md</c>, de 29/07/2026).
///
/// Eram a fonte da antiga familia <c>bootstrap</c>, apagada na RIC-264. Desde entao nenhum codigo
/// os le, mas eles continuavam aparecendo na tela Modelos de Prompt como se fossem a verdade do
/// AGENTS.md — sem os marcadores da RIC-280 e com texto de julho. O modelo vigente vive em
/// <c>bootstrap_documents</c> (M005) e e o que a tela passa a mostrar.
///
/// Idempotente. Nao ha rollback que recrie o texto: ele esta no historico do git.
/// </summary>
public class M007_DropLegacyBootstrapTemplates : IMigration
{
  public string Version => "1.6.0";
  public string Name => "Bootstrap: remove os prompt_templates obsoletos da categoria bootstrap (RIC-264)";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var filter = Builders<BsonDocument>.Filter.Regex("groupBy", new BsonRegularExpression("^bootstrap$", "i"));
    var result = await templates.DeleteManyAsync(filter);
    Console.WriteLine($"  [OK] {result.DeletedCount} prompt_template(s) obsoleto(s) da categoria bootstrap removido(s).");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] os documentos removidos nao sao recriados; o texto vive no historico do git (antes da RIC-264).");
    return Task.CompletedTask;
  }
}
