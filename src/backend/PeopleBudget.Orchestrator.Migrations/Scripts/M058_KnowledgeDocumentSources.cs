using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Inclui a documentacao do sistema e explicita o projeto do dicionario do produto.</summary>
public sealed class M058_KnowledgeDocumentSources : IMigration
{
  public string Version => "1.57.0";
  public string Name => "Fontes documentais completas e escopo de projeto do RAG";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var sources = context.Database.GetCollection<BsonDocument>("rag_folder_sources");
    await sources.UpdateOneAsync(new BsonDocument("path", "docs/peoplebudget/database"),
      Builders<BsonDocument>.Update.Set("projectSlug", "hr-peoplebudget"));
    await sources.UpdateOneAsync(new BsonDocument("path", "docs"), Builders<BsonDocument>.Update
      .SetOnInsert("_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy))
      .SetOnInsert("path", "docs").SetOnInsert("category", "system_documentation")
      .SetOnInsert("description", "Documentacao de arquitetura, operacao e guias do Workflow AI")
      .SetOnInsert("recursive", true).SetOnInsert("extensions", new BsonArray { ".md", ".txt" })
      .SetOnInsert("includePatterns", new BsonArray()).SetOnInsert("excludePatterns", new BsonArray { "peoplebudget/*" })
      .SetOnInsert("projectSlug", "workflowai").SetOnInsert("createdAt", DateTime.UtcNow),
      new UpdateOptions { IsUpsert = true });
    Console.WriteLine("  [OK] Fontes documentais cadastradas; reindexar para atualizar metadados de projeto.");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preserve as fontes e o historico de indexacao; remova explicitamente pelo Portal.");
}
