using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove as skills que so tem o cabecalho (nome e descricao), sem procedimento nenhum.
///
/// Dezesseis skills nasceram como marcador de lugar e nunca receberam corpo: uma por comando
/// (<c>git-status</c>, <c>git-commit</c>, <c>dotnet-build</c>...) ou por chamada de API
/// (<c>jira-get-issue</c>, <c>rag-search</c>...). Nenhuma estava atribuida a agente, mas todas
/// entravam na lista de skills de toda sessao de todo projeto, e a CLI podia ativa-las e receber
/// um texto vazio. O procedimento de verdade vive nas skills com corpo: <c>git-pr-open</c>,
/// <c>git-branch-setup</c>, <c>jira-connector</c>, <c>orchestrator-db-read</c>,
/// <c>code-review-quality-gate</c>, <c>weekly-leader-report</c>.
///
/// So apaga a skill da lista que CONTINUA sem corpo: se alguem tiver escrito o procedimento no
/// Portal, ela fica. Atribuicoes de agente que apontem para as apagadas sao retiradas junto.
/// Idempotente.
/// </summary>
public partial class M013_DropEmptySkills : IMigration
{
  public string Version => "1.12.0";
  public string Name => "Skills: remove as dezesseis skills so com cabecalho, sem procedimento";

  private static readonly string[] Candidates =
  [
    "ado-create-pr", "dotnet-build", "dotnet-test", "generate-report",
    "git-branch", "git-commit", "git-push", "git-status",
    "jira-add-comment", "jira-get-issue", "jira-search", "mongodb-query",
    "npm-build", "npm-test", "rag-search", "sonarqube-issues",
  ];

  [GeneratedRegex(@"\A\s*---[\s\S]*?---\s*")]
  private static partial Regex FrontmatterRegex();

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var skills = db.GetCollection<BsonDocument>("skills");
    var agents = db.GetCollection<BsonDocument>("agents");

    var found = await skills
      .Find(Builders<BsonDocument>.Filter.In("name", Candidates))
      .ToListAsync();

    var removed = 0;
    foreach (var skill in found)
    {
      var name = skill["name"].AsString;
      var content = skill.GetValue("content", BsonNull.Value);
      var body = content.IsBsonNull ? string.Empty : FrontmatterRegex().Replace(content.AsString, string.Empty).Trim();
      if (body.Length > 0)
      {
        Console.WriteLine($"  [SKIP] '{name}' ganhou corpo ({body.Length} caracteres); mantida.");
        continue;
      }

      var pulled = await agents.UpdateManyAsync(
        Builders<BsonDocument>.Filter.ElemMatch<BsonDocument>("skills", Builders<BsonDocument>.Filter.Eq("skillId", skill["_id"])),
        Builders<BsonDocument>.Update.PullFilter<BsonDocument>("skills", Builders<BsonDocument>.Filter.Eq("skillId", skill["_id"])));

      await skills.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", skill["_id"]));
      removed++;
      Console.WriteLine(pulled.ModifiedCount == 0
        ? $"  [OK] '{name}' removida."
        : $"  [OK] '{name}' removida; atribuicao retirada de {pulled.ModifiedCount} agente(s).");
    }

    if (removed == 0)
      Console.WriteLine("  [SKIP] nenhuma skill sem corpo entre as candidatas.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] skills sem corpo nao sao recriadas; a carga inicial (M002) nao as traz mais.");
    return Task.CompletedTask;
  }
}
