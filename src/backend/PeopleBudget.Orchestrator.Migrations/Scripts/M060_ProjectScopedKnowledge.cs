using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Vincula fontes e documentos a projetos; compartilhamento passa a ser explicito.</summary>
public sealed class M060_ProjectScopedKnowledge : IMigration
{
  public string Version => "1.59.0";
  public string Name => "Escopo obrigatorio de projeto no conhecimento e nas fontes";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var projects = await context.Database.GetCollection<BsonDocument>("projects").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    var bySlug = projects.ToDictionary(p => p["slug"].AsString, p => ReadGuid(p["_id"]).ToString(), StringComparer.OrdinalIgnoreCase);
    var byId = bySlug.ToDictionary(p => p.Value, p => p.Key, StringComparer.OrdinalIgnoreCase);
    var sources = context.Database.GetCollection<BsonDocument>("rag_folder_sources");
    foreach (var source in await sources.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var path = source.GetValue("path", "").AsString.Replace('\\', '/');
      var slug = InferSlug(path, bySlug) ?? source.GetValue("projectSlug", BsonNull.Value).ToString();
      var shared = path.StartsWith(".ai/_shared/", StringComparison.OrdinalIgnoreCase);
      var known = slug is not null && bySlug.TryGetValue(slug, out _);
      await sources.UpdateOneAsync(new BsonDocument("_id", source["_id"]), Builders<BsonDocument>.Update
        .Set("projectId", known ? bySlug[slug!] : string.Empty).Set("isShared", shared)
        .Set("projectSlug", known ? slug : shared ? "_shared" : "_unassigned"));
    }
    var docs = context.Database.GetCollection<BsonDocument>("rag_documents");
    var unassigned = 0;
    var writes = new List<WriteModel<BsonDocument>>();
    foreach (var doc in await docs.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var path = doc.GetValue("source", "").AsString.Replace('\\', '/');
      var metadata = doc.GetValue("metadata", new BsonDocument()).AsBsonDocument;
      var slug = InferSlug(path, bySlug);
      if (slug is null && byId.TryGetValue(metadata.GetValue("projectId", "").ToString(), out var fromId)) slug = fromId;
      var shared = path.StartsWith(".ai/_shared/", StringComparison.OrdinalIgnoreCase);
      if (slug is null && !shared) unassigned++;
      writes.Add(new UpdateOneModel<BsonDocument>(new BsonDocument("_id", doc["_id"]), Builders<BsonDocument>.Update
        .Set("metadata.projectId", slug is not null ? bySlug[slug] : string.Empty)
        .Set("metadata.projectScope", slug ?? (shared ? "_shared" : "_unassigned"))
        .Set("metadata.shared", shared ? "true" : "false")));
    }
    foreach (var batch in writes.Chunk(500))
      await docs.BulkWriteAsync(batch, new BulkWriteOptions { IsOrdered = false });
    Console.WriteLine($"  [OK] Fontes e documentos com projeto explicito. Documentos sem projeto isolados: {unassigned}.");
    await docs.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument { { "metadata.projectId", 1 }, { "category", 1 }, { "source", 1 } }, new CreateIndexOptions { Name = "idx_rag_project_category_source" }));
    await sources.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("projectId", 1), new CreateIndexOptions { Name = "idx_rag_sources_project" }));
    await context.Database.GetCollection<BsonDocument>("rag_query_logs").Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument { { "projectId", 1 }, { "ts", -1 } }, new CreateIndexOptions { Name = "idx_rag_queries_project_time" }));
  }

  private static string? InferSlug(string path, IReadOnlyDictionary<string, string> projects)
  {
    var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length >= 2 && parts[0] is ".ai" or "data" && projects.ContainsKey(parts[1])) return parts[1];
    if (path.StartsWith("docs/peoplebudget/", StringComparison.OrdinalIgnoreCase) && projects.ContainsKey("hr-peoplebudget")) return "hr-peoplebudget";
    if ((path == "docs" || path == "." || path == "README.md" || path.StartsWith("docs/", StringComparison.OrdinalIgnoreCase)) && projects.ContainsKey("workflowai")) return "workflowai";
    return null;
  }

  private static Guid ReadGuid(BsonValue value)
    => value is BsonBinaryData data ? data.ToGuid(data.SubType == BsonBinarySubType.UuidStandard ? GuidRepresentation.Standard : GuidRepresentation.CSharpLegacy)
      : Guid.Parse(value.AsString);

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Nao reintroduzir conhecimento sem escopo de projeto.");
}
