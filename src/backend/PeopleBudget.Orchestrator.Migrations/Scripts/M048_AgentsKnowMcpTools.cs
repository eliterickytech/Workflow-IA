using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Atribui aos agentes as tools dos MCPs que cada um precisa conhecer (<c>agents.tools</c>), pelo
/// nome do agente:
/// <list type="bullet">
/// <item>orchestrator (Jira e tools proprias), azure-devops, markitdown e drawio: Devops, Backend,
/// Frontend, PO, Analista de Requisitos, Review, Revisor Backend e Arquiteto;</item>
/// <item>figma e playwright: Analista de Requisitos, PO e Frontend;</item>
/// <item>mongodb-dev e mongodb-prod: Arquiteto e Backend.</item>
/// </list>
/// Entram as tools habilitadas no cadastro do servidor que existem no catalogo <c>tools</c>. As tools
/// de banco do produto (<c>product_db_*</c>) tambem aparecem no orchestrator, mas so vao para quem
/// conhece os MCPs de banco; dos demais agentes elas sao retiradas. Fora isso so acrescenta:
/// atribuicao feita pelo Portal fica. Idempotente.
/// </summary>
public class M048_AgentsKnowMcpTools : IMigration
{
  public string Version => "1.47.0";
  public string Name => "Agentes conhecem as tools dos MCPs do seu papel";

  private static readonly string[] Core =
  [
    "DevopsEngineer", "ExpertDeveloper", "FrontendSpecialist", "ProductOwner",
    "RequirementsAnalyst", "ProductOwnerFinal", "CodeReviewer", "SystemsArchitect",
  ];

  private const string ProductDbPrefix = "product_db_";

  internal static readonly IReadOnlyDictionary<string, string[]> AgentsByServer = new Dictionary<string, string[]>
  {
    ["orchestrator"] = Core,
    ["azure-devops"] = Core,
    ["markitdown"] = Core,
    ["drawio"] = Core,
    ["figma"] = ["RequirementsAnalyst", "ProductOwner", "FrontendSpecialist"],
    ["playwright"] = ["RequirementsAnalyst", "ProductOwner", "FrontendSpecialist"],
    ["mongodb-dev"] = ["SystemsArchitect", "ExpertDeveloper"],
    ["mongodb-prod"] = ["SystemsArchitect", "ExpertDeveloper"],
  };

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var agents = context.Database.GetCollection<BsonDocument>("agents");

    var toolIdsByAgent = new Dictionary<string, HashSet<BsonValue>>(StringComparer.Ordinal);
    foreach (var (serverName, agentNames) in AgentsByServer)
    {
      var server = await servers.Find(Builders<BsonDocument>.Filter.Eq("name", serverName)).FirstOrDefaultAsync();
      if (server is null)
      {
        Console.WriteLine($"  [SKIP] servidor {serverName} nao cadastrado.");
        continue;
      }

      var names = server.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
        .Where(t => t.GetValue("isEnabled", true).ToBoolean())
        .Select(t => t.GetValue("name", BsonNull.Value))
        .Where(n => n.IsString)
        .Select(n => n.AsString)
        .Where(n => serverName.StartsWith("mongodb-", StringComparison.Ordinal)
          || !n.StartsWith(ProductDbPrefix, StringComparison.Ordinal))
        .ToList();

      var ids = await tools
        .Find(Builders<BsonDocument>.Filter.And(
          Builders<BsonDocument>.Filter.In("name", names),
          Builders<BsonDocument>.Filter.Ne("isActive", false)))
        .Project(Builders<BsonDocument>.Projection.Include("_id"))
        .ToListAsync();

      foreach (var agentName in agentNames)
      {
        if (!toolIdsByAgent.TryGetValue(agentName, out var set))
          toolIdsByAgent[agentName] = set = new HashSet<BsonValue>();
        foreach (var id in ids)
          set.Add(id["_id"]);
      }
    }

    await RemoveProductDbFromOthersAsync(tools, agents);

    foreach (var (agentName, toolIds) in toolIdsByAgent)
    {
      var docs = await agents.Find(Builders<BsonDocument>.Filter.Eq("name", agentName)).ToListAsync();
      if (docs.Count == 0)
      {
        Console.WriteLine($"  [SKIP] agente {agentName} nao cadastrado.");
        continue;
      }

      foreach (var doc in docs)
      {
        var current = doc.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
          .Select(t => t.GetValue("toolId", BsonNull.Value))
          .ToHashSet();

        var missing = toolIds.Where(id => !current.Contains(id)).Select(id => (BsonValue)new BsonDocument
        {
          { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "toolId", id },
          { "isActive", true },
          { "projectId", BsonNull.Value },
          { "createdAt", DateTime.UtcNow },
          { "updatedAt", BsonNull.Value },
        }).ToList();

        if (missing.Count == 0)
          continue;

        await agents.UpdateOneAsync(
          Builders<BsonDocument>.Filter.Eq("_id", doc["_id"]),
          Builders<BsonDocument>.Update.PushEach("tools", missing).Set("updatedAt", DateTime.UtcNow));
        Console.WriteLine($"  [OK] {agentName}: {missing.Count} tool(s) atribuida(s).");
      }
    }
  }

  /// <summary>Tools de banco saem dos agentes que nao estao nos MCPs de banco.</summary>
  private static async Task RemoveProductDbFromOthersAsync(
    IMongoCollection<BsonDocument> tools, IMongoCollection<BsonDocument> agents)
  {
    var dbAgents = AgentsByServer["mongodb-dev"].Concat(AgentsByServer["mongodb-prod"]).Distinct().ToList();
    var dbToolIds = await tools
      .Find(Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression("^" + ProductDbPrefix)))
      .Project(Builders<BsonDocument>.Projection.Include("_id"))
      .ToListAsync();
    if (dbToolIds.Count == 0)
      return;

    var result = await agents.UpdateManyAsync(
      Builders<BsonDocument>.Filter.Nin("name", dbAgents),
      Builders<BsonDocument>.Update.PullFilter("tools",
        Builders<BsonDocument>.Filter.In("toolId", dbToolIds.Select(d => d["_id"]))));
    if (result.ModifiedCount > 0)
      Console.WriteLine($"  [OK] tools de banco retiradas de {result.ModifiedCount} agente(s) fora do Arquiteto e do Backend.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta automatica: remova as tools pelo Portal se preciso.");
    return Task.CompletedTask;
  }
}
