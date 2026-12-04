using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Modelo enxuto do bootstrap dos repositorios satelites.
///
/// O <c>AGENTS.md</c> pai e o do hub. O do satelite so trata o que e especifico do repositorio:
/// onde achar o hub, onde ficam as instrucoes tecnicas daquele subprojeto e onde gravar os
/// artefatos. Os wrappers <c>CLAUDE.md</c>, <c>GEMINI.md</c> e <c>copilot-instructions.md</c> do
/// satelite apenas apontam para o <c>AGENTS.md</c> local.
///
/// O modelo anterior repetia o gate de modo de trabalho, que deixou de existir no hub, e
/// carregava historico de decisoes. Como o satelite e lido toda vez que uma CLI abre naquele
/// repositorio, o texto extra era custo por sessao e instrucao contraditoria.
///
/// Substitui o conteudo de todo modelo <c>satellite-agents-template</c> cadastrado, de qualquer
/// projeto. Idempotente.
/// </summary>
public class M015_LeanSatelliteAgentsTemplate : IMigration
{
  public string Version => "1.14.0";
  public string Name => "Satelites: modelo enxuto do AGENTS.md, subordinado ao AGENTS.md do hub";

  private const string Resource = "template-content:satellite-agents-template.txt";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var content = SeedResources.ReadResourceText(Resource);

    var filter = Builders<BsonDocument>.Filter.Regex(
      "name", new BsonRegularExpression(@"templates/satellite-agents-template[.]md$", string.Empty));
    var found = await templates.Find(filter).Project(Builders<BsonDocument>.Projection.Include("name")).ToListAsync();

    if (found.Count == 0)
    {
      Console.WriteLine("  [SKIP] nenhum modelo satellite-agents-template cadastrado.");
      return;
    }

    foreach (var template in found)
    {
      await templates.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", template["_id"]),
        Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
      Console.WriteLine($"  [OK] '{template["name"].AsString}' atualizado ({content.Length} caracteres).");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git dos satelites.");
    return Task.CompletedTask;
  }
}
