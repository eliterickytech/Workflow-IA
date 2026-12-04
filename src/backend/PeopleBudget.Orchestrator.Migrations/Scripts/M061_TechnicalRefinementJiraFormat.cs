using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Template do tecnico.md no formato que sobrevive a tela e ao wiki do Jira (caminhos em lista,
/// tabela so em Testes, quebras reais) e saneamento dos refinamentos gravados com a saida da CLI
/// ainda escapada como JSON (<c>\n</c> literais na conversa e no documento).
/// </summary>
public sealed class M061_TechnicalRefinementJiraFormat : IMigration
{
  public string Version => "1.60.0";
  public string Name => "Template tecnico.md compativel com o Jira e refinamentos sem escape JSON";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    foreach (var (kind, resource) in new[] { ("prompt", "technical-prompt"), ("result", "technical-result"), ("continuation", "technical-continuation") })
      await UpdateTemplateAsync(templates, $"_shared/templates/spec-assistant/{kind}/tecnico.md", SeedResources.ReadResourceText($"template-content:{resource}.txt"));
    await UpdateTemplateAsync(templates, "_shared/templates/agents/result/systems-architect.technical-refinement.md",
      SeedResources.ReadResourceText("template-content:technical-result.txt"));

    var refinements = context.Database.GetCollection<BsonDocument>("spec_refinements");
    var fixedCount = 0;
    foreach (var refinement in await refinements.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var updated = refinement.DeepClone().AsBsonDocument;
      if (updated.TryGetValue("artifact", out var artifact) && artifact.IsString)
        updated["artifact"] = EscapedSpecText.Unescape(artifact.AsString);
      if (updated.TryGetValue("conversation", out var conversation) && conversation.IsBsonArray)
        foreach (var message in conversation.AsBsonArray.OfType<BsonDocument>())
          if (message.TryGetValue("content", out var content) && content.IsString)
            message["content"] = EscapedSpecText.Unescape(content.AsString);
      if (updated.Equals(refinement)) continue;
      await refinements.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", refinement["_id"]), updated);
      fixedCount++;
    }
    Console.WriteLine($"  [OK] {fixedCount} refinamento(s) com texto escapado corrigido(s).");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Nao reintroduzir o texto escapado nem o template que quebrava no Jira.");

  private static async Task UpdateTemplateAsync(IMongoCollection<BsonDocument> templates, string name, string content)
  {
    var filter = Builders<BsonDocument>.Filter.Eq("name", name);
    var current = await templates.Find(filter).FirstOrDefaultAsync();
    if (current is null)
    {
      Console.WriteLine($"  [SKIP] {name}: template inexistente (M036 o cria).");
      return;
    }
    if (current.GetValue("content", "").AsString.Replace("\r\n", "\n").Trim() == content.Replace("\r\n", "\n").Trim()) return;
    await templates.UpdateOneAsync(filter, Builders<BsonDocument>.Update
      .Set("content", content)
      .Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(current.GetValue("version", BsonNull.Value)))
      .Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {name}");
  }
}
