using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Cadastra a skill <c>lote-contabil-concluir-cancelamento</c> do HR PeopleBudget e a atribui ao
/// agente ExpertDeveloper nesse projeto.
///
/// A skill nasceu do script da DRHOPERACAO-947, que concluiu na mao um cancelamento de lote parado
/// em Cancelando (6). O script tinha os ids do caso fixos; a versao da skill recebe so a base do
/// cliente, o codigo do lote e a ISSUE e descobre o resto, como o worker-product faz. Os dois
/// anexos sao o script e o executor de dry-run em producao.
///
/// Skill e atribuicao ficam no escopo do projeto HR PeopleBudget: o agente e compartilhado, mas a
/// skill so faz sentido para o banco desse produto. Idempotente: skill existente tem conteudo e
/// anexos atualizados; atribuicao existente nao e duplicada.
/// </summary>
public class M018_SeedLotCancellationSkill : IMigration
{
  public string Version => "1.17.0";
  public string Name => "Skills: lote-contabil-concluir-cancelamento do HR PeopleBudget atribuida ao ExpertDeveloper";

  private const string SkillName = "lote-contabil-concluir-cancelamento";
  private const string AgentName = "ExpertDeveloper";
  private const string ProjectSlug = "hr-peoplebudget";
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  private static readonly string[] Attachments = ["concluir-cancelamento-lote.js", "dry-run-producao.js"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var project = await db.GetCollection<BsonDocument>("projects")
      .Find(Builders<BsonDocument>.Filter.Eq("slug", ProjectSlug)).FirstOrDefaultAsync();
    if (project is null)
    {
      Console.WriteLine($"  [SKIP] projeto '{ProjectSlug}' nao existe neste banco.");
      return;
    }

    var projectId = project["_id"];
    var skills = db.GetCollection<BsonDocument>("skills");
    var content = SeedResources.ReadResourceText($"skill-content:{SkillName}.SKILL.txt");
    var attachments = new BsonArray(Attachments.Select(path => new BsonDocument
    {
      { "path", path },
      { "content", ReadAttachment(path) }
    }));
    var now = DateTime.UtcNow;

    var existing = await skills.Find(Builders<BsonDocument>.Filter.Eq("name", SkillName)).FirstOrDefaultAsync();
    BsonValue skillId;
    if (existing is null)
    {
      skillId = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
      await skills.InsertOneAsync(new BsonDocument
      {
        { "_id", skillId },
        { "name", SkillName },
        { "displayName", "Lote Contabil: Concluir Cancelamento" },
        { "description", FrontmatterDescription(content) },
        { "category", "Database" },
        { "content", content },
        { "mCPServerName", BsonNull.Value },
        { "mCPToolName", BsonNull.Value },
        { "autoInvoke", false },
        { "isReadOnly", false },
        { "isActive", true },
        { "requires", new BsonArray { $"project:{ProjectSlug}" } },
        { "projectId", projectId },
        { "createdAt", now },
        { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
        { "updatedAt", now },
        { "provenance", BsonNull.Value },
        { "parameters", Parameters() },
        { "attachments", attachments },
      });
      Console.WriteLine($"  [OK] skill '{SkillName}' criada no projeto {ProjectSlug}.");
    }
    else
    {
      skillId = existing["_id"];
      await skills.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", skillId),
        Builders<BsonDocument>.Update
          .Set("content", content)
          .Set("description", FrontmatterDescription(content))
          .Set("parameters", Parameters())
          .Set("attachments", attachments)
          .Set("updatedAt", now));
      Console.WriteLine($"  [OK] skill '{SkillName}' ja existia; conteudo e anexos atualizados.");
    }

    var agents = db.GetCollection<BsonDocument>("agents");
    var agentFilter = Builders<BsonDocument>.Filter.Eq("name", AgentName);
    var agent = await agents.Find(agentFilter).FirstOrDefaultAsync();
    if (agent is null)
    {
      Console.WriteLine($"  [SKIP] agente '{AgentName}' nao existe; skill criada sem atribuicao.");
      return;
    }

    var assigned = agent.TryGetValue("skills", out var list) && list is BsonArray array
      && array.OfType<BsonDocument>().Any(s => s.GetValue("skillId", BsonNull.Value) == skillId);
    if (assigned)
    {
      Console.WriteLine($"  [SKIP] '{AgentName}' ja tem a skill.");
      return;
    }

    await agents.UpdateOneAsync(agentFilter, Builders<BsonDocument>.Update.Push("skills", new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "skillId", skillId },
      { "isActive", true },
      { "projectId", projectId },
      { "createdAt", now },
    }));
    Console.WriteLine($"  [OK] skill atribuida a '{AgentName}' no projeto {ProjectSlug}.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var skills = db.GetCollection<BsonDocument>("skills");
    var skill = await skills.Find(Builders<BsonDocument>.Filter.Eq("name", SkillName)).FirstOrDefaultAsync();
    if (skill is null)
    {
      Console.WriteLine("  [SKIP] nada a remover.");
      return;
    }

    await db.GetCollection<BsonDocument>("agents").UpdateManyAsync(
      Builders<BsonDocument>.Filter.Empty,
      Builders<BsonDocument>.Update.PullFilter<BsonDocument>("skills", Builders<BsonDocument>.Filter.Eq("skillId", skill["_id"])));
    await skills.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", skill["_id"]));
    Console.WriteLine($"  [OK] skill '{SkillName}' e atribuicoes removidas.");
  }

  /// <summary>O LogicalName do csproj usa o separador do sistema de quem compilou (barra invertida
  /// no Windows), entao o recurso e procurado pelo nome normalizado.</summary>
  private static string ReadAttachment(string path)
  {
    var wanted = $"skill-attachment:{SkillName}/{path}";
    var resource = typeof(M018_SeedLotCancellationSkill).Assembly.GetManifestResourceNames()
      .FirstOrDefault(name => name.Replace('\\', '/') == wanted)
      ?? throw new InvalidOperationException($"Anexo embutido '{wanted}' nao encontrado.");
    return SeedResources.ReadResourceText(resource);
  }

  private static BsonArray Parameters() =>
  [
    Parameter("tenantDatabase", true, "Base do cliente (TenantInformation.DataBaseName), ex.: tenant9f417c4b2351401cb25e261a3ed076d4"),
    Parameter("lotCode", true, "Codigo do lote contabil (AccountingLot.Code)"),
    Parameter("issue", true, "ISSUE do atendimento; nomeia a pasta de saida, o backup e o log de execucao", "activity"),
    Parameter("competence", false, "MM/AAAA; so quando o lote tiver mais de um processamento em Cancelando"),
    Parameter("chargeBackControlsLocks", false, "true estorna controles e travas, como o sistema faz", "default", "true", "boolean"),
  ];

  private static BsonDocument Parameter(
    string name, bool required, string description, string? source = null, string? defaultValue = null, string type = "string") => new()
  {
    { "name", name },
    { "type", type },
    { "required", required },
    { "defaultValue", defaultValue is null ? BsonNull.Value : defaultValue },
    { "description", description },
    { "source", source is null ? BsonNull.Value : source },
  };

  private static string FrontmatterDescription(string content)
  {
    foreach (var line in content.Split('\n'))
    {
      var trimmed = line.Trim();
      if (trimmed.StartsWith("description:", StringComparison.Ordinal))
        return trimmed["description:".Length..].Trim().Trim('"');
    }
    return SkillName;
  }
}
