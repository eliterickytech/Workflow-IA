using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Cada MCP que pede token do usuario declara no catalogo como recebe-lo (<c>auth</c>), e o token
/// passa a vir sempre do banco, cadastrado em Configuracao pessoal &gt; MCPs.
///
/// <para>O <c>azure-devops</c> subia sem <c>--authentication</c>, no login interativo do navegador,
/// e recebia o PAT em <c>AZURE_DEVOPS_EXT_PAT</c>, que o pacote atual nao le: a chamada ficava
/// pendurada. Agora sobe com <c>--authentication pat</c> e recebe <c>PERSONAL_ACCESS_TOKEN</c> no
/// formato Basic (<c>base64(":" + pat)</c>); sem token proprio usa o PAT do repositorio Azure DevOps
/// ja cadastrado. O comando so e trocado quando ainda e o do seed, para nao desfazer ajuste do admin.</para>
///
/// <para>Figma, Linear, Notion e Postman sao remotos e recebem o token em
/// <c>Authorization: Bearer</c>. Idempotente.</para>
/// </summary>
public class M046_McpUserTokenFromDatabase : IMigration
{
  public string Version => "1.45.0";
  public string Name => "MCP: token do usuario vindo do banco, entrega declarada no catalogo";

  internal const string AzureDevOpsSeedCommand = "npx -y @azure-devops/mcp totvstfs";
  internal const string AzureDevOpsPatCommand = "npx -y @azure-devops/mcp totvstfs --authentication pat";

  internal static readonly IReadOnlyDictionary<string, BsonDocument> Auth = new Dictionary<string, BsonDocument>
  {
    ["azure-devops"] = UserToken(
      envVar: "PERSONAL_ACCESS_TOKEN", encoding: "BasicColonBase64", fallback: "azure-devops",
      helpUrl: "https://dev.azure.com/totvstfs/_usersSettings/tokens"),
    ["figma"] = UserToken(helpUrl: "https://www.figma.com/developers/api#access-tokens"),
    ["linear"] = UserToken(fallback: "linear", helpUrl: "https://linear.app/settings/account/security"),
    ["notion"] = UserToken(helpUrl: "https://www.notion.so/profile/integrations"),
    ["postman"] = UserToken(helpUrl: "https://go.postman.co/settings/me/api-keys"),
  };

  private static BsonDocument UserToken(
    string? envVar = null, string encoding = "Raw", string? fallback = null, string? helpUrl = null)
    => new()
    {
      { "mode", "UserToken" },
      { "envVar", (BsonValue?)envVar ?? BsonNull.Value },
      { "header", BsonNull.Value },
      { "scheme", BsonNull.Value },
      { "encoding", encoding },
      { "fallbackIntegration", (BsonValue?)fallback ?? BsonNull.Value },
      { "helpUrl", (BsonValue?)helpUrl ?? BsonNull.Value },
    };

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");

    foreach (var (name, auth) in Auth)
    {
      var filter = Builders<BsonDocument>.Filter.Eq("name", name);
      var result = await servers.UpdateManyAsync(filter, Builders<BsonDocument>.Update
        .Set("auth", auth)
        .Set("updatedAt", DateTime.UtcNow));
      Console.WriteLine(result.MatchedCount > 0
        ? $"  [OK] {name}: token do usuario declarado."
        : $"  [SKIP] {name} nao cadastrado.");
    }

    var command = await servers.UpdateManyAsync(
      Builders<BsonDocument>.Filter.And(
        Builders<BsonDocument>.Filter.Eq("name", "azure-devops"),
        Builders<BsonDocument>.Filter.Eq("command", AzureDevOpsSeedCommand)),
      Builders<BsonDocument>.Update.Set("command", AzureDevOpsPatCommand).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(command.ModifiedCount > 0
      ? "  [OK] azure-devops sobe com --authentication pat."
      : "  [SKIP] comando do azure-devops ja ajustado ou personalizado.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");

    await servers.UpdateManyAsync(
      Builders<BsonDocument>.Filter.In("name", Auth.Keys),
      Builders<BsonDocument>.Update.Unset("auth"));

    await servers.UpdateManyAsync(
      Builders<BsonDocument>.Filter.And(
        Builders<BsonDocument>.Filter.Eq("name", "azure-devops"),
        Builders<BsonDocument>.Filter.Eq("command", AzureDevOpsPatCommand)),
      Builders<BsonDocument>.Update.Set("command", AzureDevOpsSeedCommand));

    Console.WriteLine("  [OK] entrega de token removida do catalogo.");
  }
}
