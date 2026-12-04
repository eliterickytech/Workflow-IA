using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Skill <c>datadog-monitoring</c> com os filtros reais do RH - Orcamento, lidos do dashboard
/// <c>q7h-iad-mhu</c> na primeira conexao do MCP: namespaces, prefixos de service, tags dos monitores,
/// aplicacao RUM, filas Pub/Sub e cluster Atlas. Sem eles, cada execucao gastava chamadas redescobrindo
/// o que define o projeto. Idempotente: so regrava o conteudo.
/// </summary>
public sealed class M065_DatadogSkillProjectFilters : IMigration
{
  public string Version => "1.64.0";
  public string Name => "Skill datadog-monitoring com os filtros do RH - Orcamento";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var content = SeedResources.ReadResourceText("skill-content:datadog-monitoring.SKILL.txt");
    var result = await context.Database.GetCollection<BsonDocument>("skills").UpdateManyAsync(
      new BsonDocument("name", "datadog-monitoring"),
      Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.MatchedCount > 0
      ? "  [OK] skill 'datadog-monitoring' atualizada com os filtros do projeto."
      : "  [SKIP] skill 'datadog-monitoring' nao cadastrada (M064 cria).");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: o conteudo anterior era o mesmo sem a tabela de filtros.");
    return Task.CompletedTask;
  }
}
