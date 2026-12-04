using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Workflow Harness: o nome que a atividade recebe quando a propria sessao do harness (CLI ou chat
/// do editor) a conduz. Na sessao com harness ligado nao se escolhe workflow: a pessoa informa a
/// ISSUE, a API cadastra a atividade com este workflow e abre a execucao conduzida pela CLI. Ele
/// nao tem grafo, nao executa no servidor e nao aparece entre as opcoes de execucao do Portal.
/// Idempotente: so insere se nao houver workflow com a chave <c>harness</c>.
/// </summary>
public class M043_HarnessWorkflow : IMigration
{
  public string Version => "1.42.0";
  public string Name => "Workflow Harness para atividades conduzidas pela sessao do harness";

  internal static readonly Guid HarnessWorkflowId = Guid.Parse("4b2a1d6e-7c3f-4e58-9a21-3f6d8c0b5e17");
  private static readonly Guid AdminUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

  internal const string Description =
    "Atividade conduzida pela sessao do harness (CLI ou chat do editor), sem MAF: a sessao analisa a ISSUE e o operador decide cada passo.";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var workflows = context.Database.GetCollection<BsonDocument>("workflows");
    if (await workflows.Find(Builders<BsonDocument>.Filter.Eq("catalogKey", "harness")).AnyAsync())
    {
      Console.WriteLine("  [SKIP] workflow Harness ja existe.");
      return;
    }

    var now = DateTime.UtcNow;
    await workflows.InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(HarnessWorkflowId, GuidRepresentation.CSharpLegacy) },
      { "name", "Harness" },
      { "description", Description },
      { "type", "Simple" },
      { "context", "General" },
      { "useRAG", false },
      { "enableCheckpoints", false },
      { "parallelFanOut", false },
      { "version", new BsonDocument { { "major", 1 }, { "minor", 0 }, { "patch", 0 } } },
      { "isActive", true },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
      { "updatedAt", now },
      { "updatedBy", BsonNull.Value },
      { "provenance", BsonNull.Value },
      { "steps", new BsonArray() },
      { "catalogKey", "harness" },
    });
    Console.WriteLine("  [OK] workflow Harness cadastrado.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var workflows = context.Database.GetCollection<BsonDocument>("workflows");
    await workflows.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", new BsonBinaryData(HarnessWorkflowId, GuidRepresentation.CSharpLegacy)));
    Console.WriteLine("  [OK] workflow Harness removido.");
  }
}
