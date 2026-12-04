using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Alinha o catalogo com a recuperacao obrigatoria e inclui o guia raiz do sistema.</summary>
public sealed class M059_ActivityKnowledgeRequired : IMigration
{
  public string Version => "1.58.0";
  public string Name => "Conhecimento obrigatorio nas atividades e guia raiz indexado";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    await context.Database.GetCollection<BsonDocument>("workflows").UpdateManyAsync(
      new BsonDocument("useRAG", new BsonDocument("$ne", true)),
      Builders<BsonDocument>.Update.Set("useRAG", true).Set("updatedAt", DateTime.UtcNow));
    await context.Database.GetCollection<BsonDocument>("rag_folder_sources").UpdateOneAsync(
      new BsonDocument("path", "."), Builders<BsonDocument>.Update
        .SetOnInsert("_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy))
        .SetOnInsert("path", ".").SetOnInsert("category", "system_documentation")
        .SetOnInsert("description", "Guia principal do Workflow AI")
        .SetOnInsert("recursive", false).SetOnInsert("extensions", new BsonArray { ".md" })
        .SetOnInsert("includePatterns", new BsonArray { "README.md" }).SetOnInsert("excludePatterns", new BsonArray())
        .SetOnInsert("projectSlug", "workflowai").SetOnInsert("createdAt", DateTime.UtcNow),
      new UpdateOptions { IsUpsert = true });
    Console.WriteLine("  [OK] Workflows com recuperacao ativa e README cadastrado como fonte documental.");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Defina explicitamente a politica de recuperacao antes de desativa-la.");
}
