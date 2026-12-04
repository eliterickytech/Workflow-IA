using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Skills de branch e de PR passam a seguir o fluxo do time por tipo de ISSUE.
///
/// A regra: Story e demais tipos nascem de <c>origin/&lt;branch de desenvolvimento&gt;</c> e o PR vai
/// para ela; Manutencao nasce de <c>origin/master</c>, o PR vai para <c>master</c> e a correcao e
/// propagada pela pipeline de merge (<c>master -> staging</c>, depois <c>staging -> dev</c>). A
/// Expedicao e o caminho inverso (<c>dev -> staging</c>, depois <c>staging -> master</c>). O nome da
/// branch de desenvolvimento vem do contexto de PR do projeto (<c>targetBranch</c>), nao do texto.
///
/// As skills diziam outra coisa: <c>git-branch-setup</c> so conhecia a base <c>dev</c>,
/// <c>git-pr-open</c> e os workflows abriam PR sempre contra <c>dev</c>, <c>backend-pr-description</c>
/// se recusava para outro destino, e <c>devops-azure-gitflow</c> mandava basear atividade em
/// <c>master</c> e usar cherry-pick. As mencoes ao workflow removido tambem saem.
///
/// Substitui o conteudo das seis skills pelo texto embutido e alinha a descricao do cadastro com
/// a do cabecalho, que e a que o harness usa para ativar a skill. Idempotente.
/// </summary>
public partial class M014_BranchBaseByIssueType : IMigration
{
  public string Version => "1.13.0";
  public string Name => "Skills: base da branch e destino do PR por tipo de ISSUE (Story x Manutencao)";

  private static readonly string[] Skills =
  [
    "git-branch-setup", "git-pr-open", "devops-azure-gitflow",
    "workflow-sdd-simple", "workflow-basic", "backend-pr-description",
  ];

  [GeneratedRegex(@"^description:\s*(?<value>.+?)\s*$", RegexOptions.Multiline)]
  private static partial Regex DescriptionRegex();

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var skills = context.Database.GetCollection<BsonDocument>("skills");

    foreach (var name in Skills)
    {
      var content = SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt");
      var update = Builders<BsonDocument>.Update
        .Set("content", content)
        .Set("updatedAt", DateTime.UtcNow);

      var description = FrontmatterDescription(content);
      if (description is not null)
        update = update.Set("description", description);

      var result = await skills.UpdateManyAsync(Builders<BsonDocument>.Filter.Eq("name", name), update);
      Console.WriteLine(result.MatchedCount == 0
        ? $"  [SKIP] skill '{name}' nao existe."
        : $"  [OK] skill '{name}' atualizada ({content.Length} caracteres).");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }

  /// <summary>Descricao do cabecalho, sem as aspas que o YAML aceita em volta do valor.</summary>
  internal static string? FrontmatterDescription(string content)
  {
    var match = DescriptionRegex().Match(content);
    if (!match.Success)
      return null;

    var value = match.Groups["value"].Value.Trim();
    if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
      value = value[1..^1];
    return value.Length == 0 ? null : value;
  }
}
