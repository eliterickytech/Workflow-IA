using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Parecer MongoDB direto ao ponto no Painel Workflow: a skill <c>mongo-query-reviewer</c> passa a pedir,
/// para cada consulta com sugestao, <c>problem</c> (o que esta ruim, com os numeros do explain),
/// <c>recommendation</c> (o que mudar) e <c>rationale</c> (por que, com o ganho esperado ou medido).
/// O painel mostra os tres em "Ver sugestao". Idempotente: so regrava a skill quando o conteudo difere.
/// </summary>
public sealed class M075_MongoReviewSuggestionFields : IMigration
{
  public string Version => "1.74.0";
  public string Name => "Revisao MongoDB: problema, recomendacao e justificativa por consulta";

  /// <summary>Skill regravada a partir da semente.</summary>
  public const string Skill = "mongo-query-reviewer";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var content = SeedResources.ReadResourceText($"skill-content:{Skill}.SKILL.txt");
    var filter = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("name", Skill),
      Builders<BsonDocument>.Filter.Ne("content", content));
    var result = await context.Database.GetCollection<BsonDocument>("skills").UpdateManyAsync(filter,
      Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.ModifiedCount > 0
      ? $"  [OK] skill '{Skill}': problem, recommendation e rationale por consulta ({result.ModifiedCount})."
      : $"  [SKIP] skill '{Skill}' ja atualizada ou nao cadastrada (M055 cria).");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: o texto anterior era o mesmo sem problem/rationale.");
    return Task.CompletedTask;
  }
}
