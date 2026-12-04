using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Infrastructure;
using PeopleBudget.Orchestrator.RAG.Embeddings;

var root = Directory.GetCurrentDirectory();
var builder = Host.CreateApplicationBuilder();
builder.Configuration
  .AddJsonFile(Path.Combine(root, "src/backend/PeopleBudget.Orchestrator.API/appsettings.json"), optional: false)
  .AddJsonFile(Path.Combine(root, "src/backend/PeopleBudget.Orchestrator.API/appsettings.Development.json"), optional: true)
  .AddUserSecrets("053a6575-923f-436e-aa7f-7503b1289903")
  .AddEnvironmentVariables()
  .AddInMemoryCollection(new Dictionary<string, string?> { ["RAG:BasePath"] = root, ["Cli:WorkingDirectory"] = root });
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDistributedMemoryCache();
var keysPath = builder.Configuration["DataProtection:KeysPath"] ?? Path.Combine(
  Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeopleBudget", "Orchestrator", "dataprotection-keys");
builder.Services.AddDataProtection().SetApplicationName("PeopleBudget.Orchestrator").PersistKeysToFileSystem(new DirectoryInfo(keysPath));
using var host = builder.Build();
using var scope = host.Services.CreateScope();
var services = scope.ServiceProvider;
var database = services.GetRequiredService<IMongoDatabase>();
Console.WriteLine($"Database: {database.DatabaseNamespace.DatabaseName}");
foreach (var project in await services.GetRequiredService<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IProjectRepository>().GetAllAsync()) Console.WriteLine($"Project: {project.Slug} | id={project.Id.Value}");
var sources = await database.GetCollection<BsonDocument>("rag_folder_sources").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
foreach (var source in sources)
  Console.WriteLine($"Source: {source.GetValue("path", "")} | category={source.GetValue("category", "")} | exists={Directory.Exists(Path.Combine(root, source.GetValue("path", "").AsString))}");
var documents = database.GetCollection<BsonDocument>("rag_documents");
Console.WriteLine($"Chunks: {await documents.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty)}");
Console.WriteLine($"Chunks com vetor completo: {await documents.CountDocumentsAsync(new BsonDocument("embedding", new BsonDocument("$size", EmbeddingDimensions.Default)))}");
var byIndexer = await documents.Aggregate<BsonDocument>(new[]
{
  new BsonDocument("$group", new BsonDocument { { "_id", "$metadata.indexer" }, { "count", new BsonDocument("$sum", 1) } })
}).ToListAsync();
foreach (var group in byIndexer) Console.WriteLine($"Origin: {group["_id"]} | chunks={group["count"]}");
var filesystemSources = await (await documents.DistinctAsync<string>("source", new BsonDocument("metadata.indexer", "filesystem-docs"))).ToListAsync();
var missingFiles = filesystemSources.Where(path => !File.Exists(Path.Combine(root, path))).ToList();
Console.WriteLine($"Arquivos indexados: {filesystemSources.Count} | referencias sem arquivo local: {missingFiles.Count}");
var indices = await documents.SearchIndexes.ListAsync();
foreach (var index in await indices.ToListAsync())
  Console.WriteLine($"Index: {index.GetValue("name", "")} | status={index.GetValue("status", "")} | queryable={index.GetValue("queryable", false)}");

var scopeCounts = await documents.Aggregate<BsonDocument>(new[] { new BsonDocument("$group", new BsonDocument { { "_id", "$metadata.projectScope" }, { "chunks", new BsonDocument("$sum", 1) } }) }).ToListAsync();
foreach (var count in scopeCounts) Console.WriteLine($"ProjectScope: {count}");
var unassigned = await (await documents.DistinctAsync<string>("source", new BsonDocument("metadata.projectScope", "_unassigned"))).ToListAsync();
foreach (var path in unassigned.Take(12)) Console.WriteLine($"Unassigned: {path}");

string? Argument(string name)
{
  var index = Array.IndexOf(args, name);
  return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

var user = Argument("--user");
if (user is null)
{
  var localUsers = await database.GetCollection<BsonDocument>("users")
    .Find(FilterDefinition<BsonDocument>.Empty).Project(new BsonDocument("projects.email", 1)).ToListAsync();
  var matchingUsers = localUsers.SelectMany(u => u.GetValue("projects", new BsonArray()).AsBsonArray.OfType<BsonDocument>())
    .Select(p => p.GetValue("email", "").AsString)
    .Where(email => email.Split('@')[0].Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
  if (matchingUsers.Count == 1) user = matchingUsers[0];
}
Console.WriteLine($"Operator: {user ?? "nao identificado"}");
if (string.IsNullOrWhiteSpace(user))
{
  if (args.Contains("--apply")) throw new InvalidOperationException("Informe --user para usar a conexao de embeddings cadastrada no Portal.");
  Console.WriteLine("Inventory only. Para reindexar: --apply --user <email-ou-id> [--force].");
  return;
}
services.GetRequiredService<IOpenAIConnectionContextAccessor>().UserIdOrEmail = user;
if (args.Contains("--retire-tdn"))
{
  await TdnKnowledgePublisher.RetirePreviousIndexAsync(services, root, Argument("--project") ?? throw new InvalidOperationException("Informe --project."));
  return;
}
if (Argument("--publish-tdn") is { } extraction)
{
  await TdnKnowledgePublisher.PublishAsync(services, root, extraction, Argument("--project") ?? throw new InvalidOperationException("Informe --project."), user);
  return;
}
if (args.Contains("--apply"))
{
  var requestedProject = Argument("--project") ?? throw new InvalidOperationException("Informe --project <slug>. A indexacao e executada por projeto.");
  var projectScope = await services.GetRequiredService<IRagProjectScopeResolver>().ResolveAsync([requestedProject]);
  var connection = await services.GetRequiredService<IOpenAIConnectionResolver>().ResolveAsync();
  if (connection is null) throw new InvalidOperationException("Usuario sem conexao de embeddings utilizavel. Nenhum documento foi alterado.");
  using (var preflight = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
  {
    var generator = services.GetRequiredService<IRagEmbeddingGenerator>();
    Console.WriteLine("Validando geracao de embeddings (limite: 45s)...");
    var vector = await generator.GenerateEmbeddingAsync("Validacao do indice de conhecimento do projeto.", preflight.Token);
    if (vector.Length != generator.ExpectedDimensions)
      throw new InvalidOperationException("Embedding de validacao incompleto. Nenhum documento foi alterado.");
    Console.WriteLine($"Embedding preflight: OK | dimensions={vector.Length}");
  }
  var result = await services.GetRequiredService<IRagDocumentIndexer>().IndexAsync(new DocumentKnowledgeIndexRequest(null, args.Contains("--force"), projectScope.ProjectIds.Single()));
  Console.WriteLine(JsonSerializer.Serialize(result));
  if (result.Warnings.Count > 0) Environment.ExitCode = 2;
}
else if (Argument("--query") is null) return;
if (Argument("--query") is { } query)
{
  var project = Argument("--project");
  var results = await services.GetRequiredService<IRagVectorSearch>().SearchAsync(query,
    PeopleBudget.Orchestrator.Domain.Enums.ERAGDocumentType.Documentation, topK: 5,
    userIdOrEmail: user, projects: project is null ? null : new[] { project });
  Console.WriteLine($"RetrievedResults: {results.Count}");
  foreach (var result in results)
    Console.WriteLine($"Hit: {result.Source} | score={result.Score:F5} | mode={result.Metadata?.GetValueOrDefault("searchType")}");
}
