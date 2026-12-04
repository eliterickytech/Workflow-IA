using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M088_CommitNoVerifyInstructions : IMigration
{
  public string Version => "1.87.0";
  public string Name => "Agentes e skills usam git commit -n sem repetir validacoes no pre-commit";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var now = DateTime.UtcNow;
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    var changedAgents = 0;
    foreach (var original in await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      CommitNoVerifyPolicy.RewriteAgent(updated);
      if (updated.Equals(original)) continue;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      updated["updatedAt"] = now;
      await ReplaceAsync(agents, original, updated);
      changedAgents++;
    }
    Console.WriteLine($"  [OK] agentes atualizados: {changedAgents}.");

    await RewriteContentsAsync(context.Database, "skills", FilterDefinition<BsonDocument>.Empty,
      d => CommitNoVerifyPolicy.DeliverySkills.Contains(d.GetValue("name", "").AsString, StringComparer.Ordinal)
        || CommitNoVerifyPolicy.HasCommand(d.GetValue("content", "").AsString), now);
    await RewriteContentsAsync(context.Database, "shared_instructions", FilterDefinition<BsonDocument>.Empty,
      d => d.GetValue("category", "") == "global-guardrails", now);
    await RewriteContentsAsync(context.Database, "prompt_templates", FilterDefinition<BsonDocument>.Empty,
      d => d.GetValue("name", "") == "_shared/templates/agents/guardrails/_shared.guardrails.md"
        || d.GetValue("name", "") == AgentPromptTemplateNames.CliStepPreamble, now);
    await RewriteContentsAsync(context.Database, "catalog_files",
      Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression(@"^[^/]+/(?:templates/agents|guardrails|instructions|agents|skills)/")),
      d => d.GetValue("name", "") is BsonString name && name.AsString is "_shared/guardrails/global.guardrails.md"
        or "_shared/templates/agents/guardrails/_shared.guardrails.md", now);
  }

  private static async Task RewriteContentsAsync(IMongoDatabase database, string name, FilterDefinition<BsonDocument> filter,
    Func<BsonDocument, bool> ensurePolicy, DateTime now)
  {
    var collection = database.GetCollection<BsonDocument>(name);
    var changed = 0;
    foreach (var original in await collection.Find(filter).ToListAsync())
    {
      if (original.GetValue("content", BsonNull.Value) is not BsonString content) continue;
      var rewritten = ensurePolicy(original) ? CommitNoVerifyPolicy.Ensure(content.AsString) : CommitNoVerifyPolicy.Rewrite(content.AsString);
      if (rewritten == content.AsString) continue;
      var updated = original.DeepClone().AsBsonDocument;
      updated["content"] = rewritten;
      updated["updatedAt"] = now;
      if (name == "prompt_templates") updated["version"] = M027_LeanTechnicalRefinement.NextTemplateVersion(original.GetValue("version", BsonNull.Value));
      await ReplaceAsync(collection, original, updated);
      changed++;
    }
    Console.WriteLine($"  [OK] {name}: {changed} cadastro(s) atualizado(s).");
  }

  private static async Task ReplaceAsync(IMongoCollection<BsonDocument> collection, BsonDocument original, BsonDocument updated)
  {
    var result = await collection.ReplaceOneAsync(original, updated);
    if (result.ModifiedCount != 1) throw new InvalidOperationException("Cadastro alterado concorrentemente; revisar antes de reaplicar a migration.");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Restaurar o snapshot dos cadastros sem sobrescrever personalizacoes posteriores.");
}
