using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

internal static partial class TdnKnowledgePublisher
{
  public static async Task RetirePreviousIndexAsync(IServiceProvider services, string root, string slug)
  {
    var database = services.GetRequiredService<IMongoDatabase>();
    var source = await database.GetCollection<BsonDocument>("rag_folder_sources")
      .Find(new BsonDocument("path", new BsonRegularExpression("^storage/knowledge/" + Regex.Escape(slug) + "/tdn/"))).SingleAsync();
    var mirror = source["path"].AsString;
    var activeCatalog = await database.GetCollection<BsonDocument>("catalog_files").Find(new BsonDocument
    {
      { "name", new BsonRegularExpression("^" + Regex.Escape(slug + "/stack/business-rules/")) }, { "isActive", true }
    }).ToListAsync();
    Console.WriteLine($"TDN no catalogo: ativos={activeCatalog.Count(f => PageId().IsMatch(f.GetValue("content", "").AsString))} | regras de outra origem preservadas={activeCatalog.Count(f => !PageId().IsMatch(f.GetValue("content", "").AsString))}");
    var documents = database.GetCollection<BsonDocument>("rag_documents");
    var current = await documents.Aggregate<BsonDocument>(new[]
    {
      new BsonDocument("$match", new BsonDocument("source", new BsonRegularExpression("^" + Regex.Escape(mirror + "/")))),
      new BsonDocument("$group", new BsonDocument
      {
        { "_id", "$source" }, { "count", new BsonDocument("$sum", 1) },
        { "expected", new BsonDocument("$first", "$metadata.chunkCount") },
        { "hashes", new BsonDocument("$addToSet", "$metadata.fileHash") },
        { "indices", new BsonDocument("$addToSet", "$metadata.chunkIndex") },
        { "minimumDimension", new BsonDocument("$min", new BsonDocument("$size", "$embedding")) },
        { "maximumDimension", new BsonDocument("$max", new BsonDocument("$size", "$embedding")) }
      })
    }).ToListAsync();
    var allFiles = Directory.GetFiles(Path.Combine(root, mirror), "*.md", SearchOption.AllDirectories);
    var files = new List<string>();
    foreach (var file in allFiles)
    {
      var sections = (await File.ReadAllTextAsync(file)).Replace("\r\n", "\n").Split("\n---\n");
      if (sections.Length < 3) throw new InvalidOperationException("Envelope TDN invalido: " + file);
      if (Regex.IsMatch(sections[1], @"[\p{L}\p{N}]")) files.Add(file);
      else Console.WriteLine("TDN sem corpo textual: " + Path.GetRelativePath(root, file).Replace('\\', '/'));
    }
    if (current.Count != files.Count || files.Count == 0) throw new InvalidOperationException($"TDN nova ainda nao foi indexada por completo: {current.Count}/{files.Count} documentos com corpo textual.");
    foreach (var file in files)
    {
      var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
      var indexed = current.Single(d => d["_id"] == relative);
      var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(await File.ReadAllTextAsync(file))));
      if (indexed["count"].ToInt32() != int.Parse(indexed["expected"].AsString)
          || indexed["indices"].AsBsonArray.Count != indexed["count"].ToInt32()
          || indexed["hashes"].AsBsonArray.Count != 1 || indexed["hashes"][0] != hash
          || indexed["minimumDimension"].ToInt32() != 1024 || indexed["maximumDimension"].ToInt32() != 1024)
        throw new InvalidOperationException("TDN nova possui documento incompleto: " + relative);
    }
    await PreserveCustomRuleSourceAsync(database, slug, source["projectId"].AsString, activeCatalog);
    var oldFilter = new BsonDocument("$and", new BsonArray
    {
      new BsonDocument("source", new BsonRegularExpression("^\\.ai/" + Regex.Escape(slug) + "/stack/business-rules/")),
      new BsonDocument("metadata.indexer", "filesystem-docs"),
      new BsonDocument("metadata.sourceUrl", new BsonRegularExpression("^https://tdn\\.totvs\\.com/"))
    });
    var backup = await documents.Find(oldFilter).Project(Builders<BsonDocument>.Projection.Exclude("embedding")).ToListAsync();
    await File.WriteAllTextAsync(Path.Combine(root, mirror, "../previous-index-before-retirement.json"), new BsonArray(backup).ToJson(new MongoDB.Bson.IO.JsonWriterSettings { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson }), new UTF8Encoding(false));
    var retired = await documents.DeleteManyAsync(oldFilter);
    Console.WriteLine($"TDN validada: documentos={allFiles.Length} | indexados={files.Count} | sem corpo textual={allFiles.Length - files.Count} | chunks={current.Sum(d => d["count"].ToInt32())} | hashes e vetores completos | chunks anteriores retirados={retired.DeletedCount}");
  }

  public static async Task PublishAsync(IServiceProvider services, string root, string input, string slug, string userEmail)
  {
    var staging = Path.GetFullPath(Path.Combine(root, input));
    var workspace = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    if (!staging.StartsWith(workspace, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(staging))
      throw new ArgumentException("A extracao precisa existir dentro do repositorio.");
    var project = (await services.GetRequiredService<IProjectRepository>().GetAllAsync()).Single(p => p.Slug == slug);
    var actor = await services.GetRequiredService<IUserRepository>().GetByEmailAsync(userEmail)
      ?? throw new InvalidOperationException("Operador nao encontrado.");
    var database = services.GetRequiredService<IMongoDatabase>();
    var catalog = database.GetCollection<BsonDocument>("catalog_files");
    var prefix = $"{slug}/stack/business-rules/";
    var oldFiles = await catalog.Find(new BsonDocument("name", new BsonRegularExpression("^" + Regex.Escape(prefix)))).ToListAsync();
    var files = Directory.GetFiles(staging, "*.md", SearchOption.AllDirectories);
    if (files.Length == 0) throw new InvalidOperationException("Extracao sem documentos.");
    using var trace = JsonDocument.Parse(await File.ReadAllTextAsync(staging + "-trace.json"));
    if (trace.RootElement.GetProperty("stats").GetProperty("total_pages").GetInt32() != files.Length
        || trace.RootElement.GetProperty("stats").GetProperty("total_roots").GetInt32() != 2)
      throw new InvalidOperationException("Contagem de documentos difere do dump das duas raizes.");
    var prepared = new List<(string Relative, string Content)>();
    var ids = new HashSet<string>();
    foreach (var file in files)
    {
      var text = await File.ReadAllTextAsync(file);
      var id = PageId().Match(text).Groups[1].Value;
      if (id.Length == 0 || !ids.Add(id)) throw new InvalidOperationException($"Fonte TDN ausente ou duplicada: {file}");
      foreach (Match image in ImageLink().Matches(text))
      {
        var target = image.Groups[1].Value;
        if (Uri.TryCreate(target, UriKind.Absolute, out _)) throw new InvalidOperationException("Imagem externa na extracao: " + target);
        var imagePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, Uri.UnescapeDataString(target)));
        if (!imagePath.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(imagePath))
          throw new InvalidOperationException("Anexo local ausente ou fora da extracao: " + target);
      }
      prepared.Add((Path.GetRelativePath(staging, file).Replace('\\', '/'), text.Replace("<PROJETO-ATIVO>", slug.ToUpperInvariant())));
    }
    if (!ids.Contains("745751561") || !ids.Contains("737559737"))
      throw new InvalidOperationException("A publicacao exige as duas raizes TDN confirmadas.");

    var relativeMirror = $"storage/knowledge/{slug}/tdn/{DateTime.UtcNow:yyyyMMddTHHmmssfff}";
    var mirror = Path.Combine(root, relativeMirror);
    foreach (var file in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
    {
      var destination = Path.Combine(mirror, Path.GetRelativePath(staging, file));
      Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
      File.Copy(file, destination, overwrite: false);
    }
    await File.WriteAllTextAsync(Path.Combine(staging, "../tdn-catalog-before.json"), new BsonArray(oldFiles).ToJson(new MongoDB.Bson.IO.JsonWriterSettings { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson }), new UTF8Encoding(false));
    var family = await services.GetRequiredService<ICatalogFamilyRepository>().GetByNameAsync("catalog-files");
    var writes = new List<WriteModel<BsonDocument>>();
    var names = new HashSet<string>();
    foreach (var item in prepared)
    {
      var name = prefix + item.Relative;
      names.Add(name);
      await File.WriteAllTextAsync(Path.Combine(mirror, item.Relative), item.Content, new UTF8Encoding(false));
      var projectedDirectory = Path.GetDirectoryName(Path.Combine(root, ".ai", name))!;
      var content = ImageLink().Replace(item.Content, match =>
      {
        var asset = Path.GetFullPath(Path.Combine(mirror, Path.GetDirectoryName(item.Relative) ?? "", Uri.UnescapeDataString(match.Groups[1].Value)));
        var target = Path.GetRelativePath(projectedDirectory, asset).Replace('\\', '/');
        return match.Value.Replace(match.Groups[1].Value, target);
      });
      var existing = oldFiles.FirstOrDefault(f => f["name"] == name);
      if (existing is null)
      {
        var record = CatalogFile.Create(name, "stack", content, actor.Id.Value, project.Id.Value);
        if (family is not null) record.AssignFamily(family.Id.Value);
        writes.Add(new InsertOneModel<BsonDocument>(record.ToBsonDocument()));
      }
      else
      {
        writes.Add(new UpdateOneModel<BsonDocument>(new BsonDocument("_id", existing["_id"]),
          Builders<BsonDocument>.Update.Set("content", content).Set("isActive", true)
            .Set("projectId", new BsonBinaryData(project.Id.Value, GuidRepresentation.CSharpLegacy))
            .Set("updatedBy", new BsonBinaryData(actor.Id.Value, GuidRepresentation.CSharpLegacy)).Set("updatedAt", DateTime.UtcNow)));
      }
    }
    foreach (var file in oldFiles.Where(f => !names.Contains(f["name"].AsString) && PageId().IsMatch(f.GetValue("content", "").AsString)))
      writes.Add(new UpdateOneModel<BsonDocument>(new BsonDocument("_id", file["_id"]),
        Builders<BsonDocument>.Update.Set("isActive", false).Set("updatedAt", DateTime.UtcNow)));
    foreach (var batch in writes.Chunk(100)) await catalog.BulkWriteAsync(batch);

    var sources = database.GetCollection<BsonDocument>("rag_folder_sources");
    var oldSourcePath = $".ai/{slug}/stack/business-rules";
    var oldSource = await sources.Find(new BsonDocument("path", new BsonRegularExpression("^storage/knowledge/" + Regex.Escape(slug) + "/tdn/"))).FirstOrDefaultAsync()
      ?? await sources.Find(new BsonDocument("path", oldSourcePath)).FirstOrDefaultAsync();
    var source = new BsonDocument
    {
      { "_id", oldSource?.GetValue("_id", BsonNull.Value) ?? new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "path", relativeMirror }, { "category", "business_rules" }, { "description", "TDN: duas raizes, extracao autenticada completa" },
      { "projectId", project.Id.Value.ToString() }, { "projectSlug", slug }, { "isShared", false },
      { "recursive", true }, { "extensions", new BsonArray { ".md" } }, { "includePatterns", new BsonArray() },
      { "excludePatterns", new BsonArray() }, { "createdAt", DateTime.UtcNow }
    };
    await sources.ReplaceOneAsync(new BsonDocument("_id", source["_id"]), source, new ReplaceOptions { IsUpsert = true });
    await sources.UpdateOneAsync(new BsonDocument("path", $".ai/{slug}/stack"),
      Builders<BsonDocument>.Update.AddToSet("excludePatterns", "business-rules/*"));
    await PreserveCustomRuleSourceAsync(database, slug, project.Id.Value.ToString(), oldFiles.Where(f => f.GetValue("isActive", true).AsBoolean).ToList());
    Console.WriteLine($"TDN publicada: documentos={prepared.Count} | catalog_files atualizado | mirror={relativeMirror}");
    Console.WriteLine("Reindexe o projeto antes de retirar os chunks TDN anteriores. Projecoes .ai nao foram escritas.");
  }

  private static async Task PreserveCustomRuleSourceAsync(IMongoDatabase database, string slug, string projectId, IReadOnlyList<BsonDocument> catalog)
  {
    var prefix = slug + "/stack/business-rules/";
    var custom = catalog.Where(f => !PageId().IsMatch(f.GetValue("content", "").AsString))
      .Select(f => f["name"].AsString[prefix.Length..]).ToList();
    if (custom.Count == 0) return;
    await database.GetCollection<BsonDocument>("rag_folder_sources").UpdateOneAsync(new BsonDocument("path", ".ai/" + prefix.TrimEnd('/')),
      Builders<BsonDocument>.Update.SetOnInsert("_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy))
        .SetOnInsert("createdAt", DateTime.UtcNow).Set("category", "business_rules")
        .Set("description", "Regras do projeto de outras origens, preservadas na atualizacao TDN")
        .Set("projectId", projectId).Set("projectSlug", slug).Set("isShared", false).Set("recursive", true)
        .Set("extensions", new BsonArray { ".md", ".txt" }).Set("includePatterns", new BsonArray(custom))
        .Set("excludePatterns", new BsonArray()), new UpdateOptions { IsUpsert = true });
    foreach (var file in custom) Console.WriteLine("Regra de outra origem mantida na indexacao: " + file);
  }

  [GeneratedRegex(@"^\*\*Fonte URL:\*\*\s+https://tdn\.totvs\.com/pages/viewpage\.action\?pageId=(\d+)", RegexOptions.Multiline)]
  private static partial Regex PageId();
  [GeneratedRegex(@"!\[[^\]]*\]\(([^)]+)\)")]
  private static partial Regex ImageLink();
}
