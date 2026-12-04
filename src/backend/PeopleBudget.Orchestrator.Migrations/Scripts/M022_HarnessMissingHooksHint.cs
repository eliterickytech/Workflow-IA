using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Passo 0 do AGENTS.md: o que fazer quando a sessao comeca sem bloco nenhum.
///
/// Sem hook rodando nao ha pergunta, contexto nem id da sessao, e o passo 1 lia "bloco ausente"
/// como falta de token. No Codex isso acontece de verdade: os hooks do repositorio so rodam depois
/// de revisados e confiados em <c>/hooks</c>. O passo 0 passa a separar os dois casos e manda nao
/// inventar o id. Substitui o texto do modelo compartilhado pelo texto embutido. Idempotente.
/// </summary>
public class M022_HarnessMissingHooksHint : IMigration
{
  public string Version => "1.21.0";
  public string Name => "Harness: passo 0 do AGENTS.md para sessao sem bloco nenhum (hooks nao rodaram)";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var template = SeedResources.ReadText("AGENTS.template.md");
    var shared = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
      Builders<BsonDocument>.Filter.Eq("fileName", "AGENTS.md"));
    var result = await context.Database.GetCollection<BsonDocument>("bootstrap_documents").UpdateOneAsync(shared,
      Builders<BsonDocument>.Update.Set("template", template).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.MatchedCount == 0
      ? "  [SKIP] modelo compartilhado do AGENTS.md ausente (rode a M005)."
      : $"  [OK] modelo compartilhado do AGENTS.md substituido ({template.Length} caracteres).");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }
}
