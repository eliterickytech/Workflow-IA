using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Alinha geracao da descricao, coordenacao da entrega e publicacao do PR.
/// Regrava somente as quatro skills envolvidas, sem alterar agentes, vinculos ou templates.
/// Os recursos de skill-content tambem sao usados na carga inicial. Idempotente.
/// </summary>
public class M054_AlignPullRequestSkillResponsibilities : IMigration
{
  public string Version => "1.53.0";
  public string Name => "Skills de PR: descricao completa, coordenacao e publicacao sem regras conflitantes";

  private static readonly string[] Skills =
  [
    "backend-pr-description", "frontend-pr-description", "git-pr-open", "pr-azure-devops",
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var now = DateTime.UtcNow;

    foreach (var name in Skills)
    {
      var content = SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt");
      var description = content.Split('\n')
        .Select(line => line.Trim())
        .First(line => line.StartsWith("description:", StringComparison.Ordinal))
        ["description:".Length..].Trim().Trim('"');

      var result = await skills.UpdateManyAsync(
        Builders<BsonDocument>.Filter.Eq("name", name),
        Builders<BsonDocument>.Update
          .Set("content", content)
          .Set("description", description)
          .Set("updatedAt", now));
      Console.WriteLine(result.MatchedCount > 0
        ? $"  [OK] skill '{name}' atualizada ({result.MatchedCount} cadastro(s))."
        : $"  [SKIP] skill '{name}' nao cadastrada.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem restauracao automatica: o conteudo anterior esta no historico do git.");
    return Task.CompletedTask;
  }
}
