using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Registra no catalogo <c>tools</c> as tools que os servidores anunciam e que ainda nao estavam
/// la, e refaz a atribuicao da <see cref="M048_AgentsKnowMcpTools"/>.
///
/// <para>O catalogo so ganha tool nova quando o servidor e ativado pelo Portal. As tools que
/// entraram no orchestrator por migration (<c>jira_create_issue</c>, <c>jira_update_status</c>,
/// <c>devops_pr_context</c>, <c>jira_download_attachments</c> e outras) e a
/// <c>product_db_list_tenants</c> dos servidores de banco ficaram de fora, e a M048 nao tinha o que
/// atribuir. A descricao vem do cadastro do servidor. Idempotente.</para>
/// </summary>
public class M049_CatalogMissingServerTools : IMigration
{
  public string Version => "1.48.0";
  public string Name => "Catalogo de tools completo para os servidores dos agentes";

  private static readonly Guid SystemUser = Guid.Parse("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var tools = context.Database.GetCollection<BsonDocument>("tools");

    var existing = (await tools.Find(FilterDefinition<BsonDocument>.Empty)
        .Project(Builders<BsonDocument>.Projection.Include("name"))
        .ToListAsync())
      .Select(d => d.GetValue("name", BsonNull.Value))
      .Where(n => n.IsString)
      .Select(n => n.AsString)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    var created = 0;
    foreach (var serverName in M048_AgentsKnowMcpTools.AgentsByServer.Keys)
    {
      var server = await servers.Find(Builders<BsonDocument>.Filter.Eq("name", serverName)).FirstOrDefaultAsync();
      if (server is null)
        continue;

      foreach (var tool in server.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>())
      {
        var name = tool.GetValue("name", BsonNull.Value);
        if (!name.IsString || !tool.GetValue("isEnabled", true).ToBoolean() || !existing.Add(name.AsString))
          continue;

        var description = tool.GetValue("description", BsonNull.Value);
        var now = DateTime.UtcNow;
        await tools.InsertOneAsync(new BsonDocument
        {
          { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "name", name.AsString },
          { "displayName", name.AsString },
          { "content", description.IsString ? description.AsString : string.Empty },
          { "whenToUse", string.Empty },
          { "example", string.Empty },
          { "createdBy", new BsonBinaryData(SystemUser, GuidRepresentation.CSharpLegacy) },
          { "updatedBy", BsonNull.Value },
          { "isActive", true },
          { "projectId", BsonNull.Value },
          { "createdAt", now },
          { "updatedAt", now },
        });
        created++;
      }
    }

    Console.WriteLine($"  [OK] {created} tool(s) registrada(s) no catalogo.");

    await new M048_AgentsKnowMcpTools().UpAsync(context);
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: as tools registradas existem nos servidores.");
    return Task.CompletedTask;
  }
}
