using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M089_MongoReviewApplicability : IMigration
{
  public string Version => "1.88.0";
  public string Name => "Revisao MongoDB condicionada ao diff de acesso a dados, sem bloqueio de frontend";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var now = DateTime.UtcNow;
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      MongoReviewApplicabilityPolicy.RewriteAgent(updated);
      if (updated.Equals(original)) continue;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      updated["updatedAt"] = now;
      await ReplaceAsync(agents, original, updated);
    }
    foreach (var collectionName in new[] { "skills", "prompt_templates", "shared_instructions", "catalog_files" })
    {
      var collection = context.Database.GetCollection<BsonDocument>(collectionName);
      var filter = collectionName == "catalog_files"
        ? Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression(@"^[^/]+/(?:templates/agents|guardrails|instructions|agents|skills)/"))
        : FilterDefinition<BsonDocument>.Empty;
      foreach (var original in await collection.Find(filter).ToListAsync())
      {
        if (original.GetValue("content", BsonNull.Value) is not BsonString content) continue;
        var name = original.GetValue("name", "").AsString;
        var ensure = collectionName == "skills" && name is "git-pr-open" or "mongo-query-reviewer"
          || collectionName == "prompt_templates" && name == AgentPromptTemplateNames.CliStepPreamble;
        var rewritten = ensure ? MongoReviewApplicabilityPolicy.Ensure(content.AsString) : MongoReviewApplicabilityPolicy.Rewrite(content.AsString);
        var description = original.GetValue("description", BsonNull.Value);
        var updatedDescription = description is BsonString text ? new BsonString(MongoReviewApplicabilityPolicy.Rewrite(text.AsString)) : description;
        if (rewritten == content.AsString && updatedDescription == description) continue;
        var updated = original.DeepClone().AsBsonDocument;
        updated["content"] = rewritten;
        if (description is BsonString) updated["description"] = updatedDescription;
        updated["updatedAt"] = now;
        if (collectionName == "prompt_templates") updated["version"] = M027_LeanTechnicalRefinement.NextTemplateVersion(original.GetValue("version", BsonNull.Value));
        await ReplaceAsync(collection, original, updated);
      }
    }
  }

  private static async Task ReplaceAsync(IMongoCollection<BsonDocument> collection, BsonDocument original, BsonDocument updated)
  {
    if ((await collection.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
      throw new InvalidOperationException("Cadastro alterado concorrentemente; revisar antes de reaplicar a migration.");
  }

  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar o historico dos cadastros e as personalizacoes posteriores.");
}
