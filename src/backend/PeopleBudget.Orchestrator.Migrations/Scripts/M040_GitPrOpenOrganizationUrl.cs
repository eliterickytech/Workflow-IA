using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Link do PR na <c>git-pr-open</c>: a M039 montava <c>https://dev.azure.com/{azureOrganization}/...</c>,
/// mas o <c>azureOrganization</c> que a tool <c>devops_pr_context</c> devolve ja e a URL da
/// organizacao (<c>https://dev.azure.com/totvstfs</c>), e o link saia com o endereco duplicado.
/// Regrava o texto da skill a partir do recurso embutido. Idempotente.
/// </summary>
public class M040_GitPrOpenOrganizationUrl : IMigration
{
  public string Version => "1.39.0";
  public string Name => "git-pr-open: link do PR usa a organizacao como vem do cadastro";

  private const string Skill = "git-pr-open";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var content = SeedResources.ReadResourceText($"skill-content:{Skill}.SKILL.txt");
    var result = await skills.UpdateManyAsync(
      Builders<BsonDocument>.Filter.Eq("name", Skill),
      Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.MatchedCount == 0
      ? $"  [SKIP] skill '{Skill}' nao existe."
      : $"  [OK] skill '{Skill}' atualizada.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }
}
