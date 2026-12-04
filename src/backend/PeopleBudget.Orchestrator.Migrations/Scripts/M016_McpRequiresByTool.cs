using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Ajusta o <c>requires</c> de dois servidores MCP para o filtro por capacidade poder valer.
///
/// O <c>requires</c> do servidor era gravado e nao era consultado; gateway e workflow passaram a
/// aplica-lo. Dois cadastros estavam escritos de um jeito que, com o filtro ligado, esconderia
/// tools que o projeto precisa:
///
/// O servidor proprio do orquestrador exigia <c>tracker:jira</c> no servidor inteiro, e ele
/// serve tambem leitura de banco e tracking de workflow. Num projeto com outro tracker as vinte
/// tools sumiriam. A exigencia passou para as tres tools de Jira, no codigo do conjunto; o
/// servidor fica sem requisito.
///
/// O <c>azure-devops</c> exigia repositorio E tracker no Azure DevOps. Nenhum projeto usa o
/// Azure DevOps como tracker, entao o servidor nunca seria oferecido. Fica so o repositorio.
///
/// Idempotente: so altera o cadastro que ainda esta com o valor antigo.
/// </summary>
public class M016_McpRequiresByTool : IMigration
{
  public string Version => "1.15.0";
  public string Name => "MCP: requisito de tracker sai do servidor proprio e vai para as tools de Jira";

  private const string NativeMarker = "ORCHESTRATOR_NATIVE";
  private const string AzureDevOpsServer = "azure-devops";

  private static readonly string[] OwnServerOldRequires = ["tracker:jira"];
  private static readonly string[] AzureDevOpsOldRequires = ["repository:azuredevops", "tracker:azuredevops"];
  private static readonly string[] AzureDevOpsNewRequires = ["repository:azuredevops"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");

    var own = await servers.UpdateManyAsync(
      OwnServer() & Builders<BsonDocument>.Filter.Eq("requires", new BsonArray(OwnServerOldRequires)),
      Touch(Builders<BsonDocument>.Update.Set("requires", new BsonArray())));
    Console.WriteLine($"  [OK] servidor proprio sem requisito: {own.ModifiedCount} cadastro(s).");

    var azure = await servers.UpdateManyAsync(
      AzureDevOps() & Builders<BsonDocument>.Filter.Eq("requires", new BsonArray(AzureDevOpsOldRequires)),
      Touch(Builders<BsonDocument>.Update.Set("requires", new BsonArray(AzureDevOpsNewRequires))));
    Console.WriteLine($"  [OK] azure-devops exige so o repositorio: {azure.ModifiedCount} cadastro(s).");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");

    await servers.UpdateManyAsync(
      OwnServer() & Builders<BsonDocument>.Filter.Eq("requires", new BsonArray()),
      Touch(Builders<BsonDocument>.Update.Set("requires", new BsonArray(OwnServerOldRequires))));

    await servers.UpdateManyAsync(
      AzureDevOps() & Builders<BsonDocument>.Filter.Eq("requires", new BsonArray(AzureDevOpsNewRequires)),
      Touch(Builders<BsonDocument>.Update.Set("requires", new BsonArray(AzureDevOpsOldRequires))));

    Console.WriteLine("  [OK] requires anteriores restaurados.");
  }

  private static FilterDefinition<BsonDocument> OwnServer()
    => Builders<BsonDocument>.Filter.Regex("command", new BsonRegularExpression(NativeMarker, string.Empty));

  private static FilterDefinition<BsonDocument> AzureDevOps()
    => Builders<BsonDocument>.Filter.Eq("name", AzureDevOpsServer);

  private static UpdateDefinition<BsonDocument> Touch(UpdateDefinition<BsonDocument> update)
    => update.Set("updatedAt", DateTime.UtcNow);
}
