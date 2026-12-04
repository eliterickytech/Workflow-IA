using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Substitui servidores MCP de terceiros por implementacoes C# no gateway HTTP.</summary>
public sealed class M104_NativeMafHttpConnectors : IMigration
{
  public string Version => "1.103.0";
  public string Name => "MCPs C# no MAF e HTTP da API, sem processos ou servidores MCP de terceiros";
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var now = DateTime.UtcNow;
    foreach (var original in await servers.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var updated = Convert(original);
      if (!updated.Equals(original))
      {
        updated["updatedAt"] = now;
        if ((await servers.ReplaceOneAsync(original, updated)).ModifiedCount != 1)
          throw new InvalidOperationException("Cadastro MCP alterado concorrentemente; execute novamente a migration.");
      }
      if (NativeMcpConnector.Key(updated.GetValue("command", "").AsString) is { } key && NativeConnectorCatalog.All.TryGetValue(key, out var catalog))
        foreach (var native in catalog)
        {
          var existing = await tools.Find(new BsonDocument("name", native.Name)).FirstOrDefaultAsync();
          if (existing is null)
            await tools.InsertOneAsync(new BsonDocument {
              { "_id", Id() }, { "name", native.Name }, { "displayName", native.Name }, { "content", native.Description },
              { "isActive", true }, { "createdAt", now }, { "updatedAt", now },
              { "createdBy", new BsonBinaryData(Guid.Empty, GuidRepresentation.CSharpLegacy) }, { "updatedBy", BsonNull.Value } });
          else if (existing.GetValue("content", "") != native.Description)
            await tools.UpdateOneAsync(new BsonDocument("_id", existing["_id"]), Builders<BsonDocument>.Update.Set("content", native.Description).Set("updatedAt", now));
        }
      Console.WriteLine($"  MCP {updated.GetValue("name", "")}: {updated["command"]}; IDs, vinculos e credenciais pessoais preservados.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Restaurar MCPs externos exige decisao explicita; credenciais e historico foram preservados.");

  public static BsonDocument Convert(BsonDocument original)
  {
    var result = original.DeepClone().AsBsonDocument;
    var command = result.GetValue("command", BsonNull.Value).IsString ? result["command"].AsString : null;
    var name = result.GetValue("name", "").AsString;
    var key = NativeMcpConnector.Key(command) ?? (NativeConnectorCatalog.All.ContainsKey(name) ? name : FromCommand(command + " " + string.Join(" ", result.GetValue("args", new BsonArray()).AsBsonArray.Select(a => a.ToString()))));
    var core = command == INativeMcpToolHost.NativeMarker;
    result["transport"] = "StreamableHttp";
    result["serverUrl"] = "/mcp";
    result["args"] = new BsonArray();
    if (core) return result;
    if (key is null || !NativeConnectorCatalog.All.TryGetValue(key, out var catalog))
    {
      result["isActive"] = false;
      result["command"] = "{MAF_IMPLEMENTATION_REQUIRED}";
      return result;
    }
    result["command"] = NativeMcpConnector.Command(key);
    var previous = result.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>().ToList();
    var tools = new BsonArray();
    foreach (var native in catalog)
    {
      var tool = previous.FirstOrDefault(t => t.GetValue("name", "") == native.Name)?.DeepClone().AsBsonDocument
        ?? new BsonDocument { { "_id", Id() }, { "mcpServerId", result["_id"] }, { "name", native.Name }, { "isEnabled", true } };
      tool["description"] = native.Description; tools.Add(tool);
    }
    foreach (var legacy in previous.Where(t => !catalog.Any(n => n.Name == t.GetValue("name", ""))))
    {
      var disabled = legacy.DeepClone().AsBsonDocument; disabled["isEnabled"] = false; tools.Add(disabled);
    }
    result["tools"] = tools;
    if (result.GetValue("auth", BsonNull.Value) is BsonDocument auth)
    {
      auth["envVar"] = BsonNull.Value;
      auth["header"] = "Authorization"; auth["scheme"] = "Bearer"; auth["encoding"] = "raw";
    }
    if (result.GetValue("environment", BsonNull.Value) is BsonDocument environment)
      foreach (var field in environment.Names.Where(n => n.Contains("TOKEN", StringComparison.OrdinalIgnoreCase)
        || n.Contains("SECRET", StringComparison.OrdinalIgnoreCase) || n.Contains("API_KEY", StringComparison.OrdinalIgnoreCase)).ToArray()) environment.Remove(field);
    return result;
  }
  private static string? FromCommand(string? command)
  {
    if (command is null) return null;
    foreach (var (package, key) in new[] { ("@azure-devops/mcp", "azure-devops"), ("@drawio/mcp", "drawio"), ("@playwright/mcp", "playwright"), ("markitdown-mcp", "markitdown"), ("sonarqube-mcp", "sonarqube") })
      if (command.Contains(package, StringComparison.OrdinalIgnoreCase)) return key;
    return null;
  }
  private static BsonBinaryData Id() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
}
