using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Carga inicial de dado: os catalogos globais que o sistema precisa para
/// funcionar, mais o projeto e o usuario de bootstrap.
///
/// Os catalogos vem dos arquivos de <c>Seed/</c>, exportados do estado final
/// do banco. Todos tem <c>projectId</c> nulo — sao globais, nao pertencem a
/// projeto nenhum — entao a ordem entre eles so importa para as FKs internas:
/// agentes apontam para <c>llm_providers</c> e <c>prompt_forms</c>, e skills
/// se ligam a <c>mcp_servers</c> por nome.
///
/// O projeto e o usuario de bootstrap existem por uma razao estrutural: a
/// identidade no orquestrador e POR PROJETO (email, senha e papeis vivem em
/// <c>users.projects[]</c>) e o login exige uma membership com projectId para
/// emitir o JWT. Base sem projeto e sem usuario nao tem por onde entrar — nao
/// ha fluxo de primeiro acesso que crie o primeiro admin, porque aprovar
/// solicitacao de acesso ja exige um admin.
///
/// A senha NUNCA vem de arquivo: sai de <c>INITIAL_ADMIN_PASSWORD</c>, com um
/// default de troca obrigatoria e aviso no console quando a variavel falta.
///
/// Idempotente: tudo e upsert por _id, e o projeto tambem e procurado por slug
/// (indice unico) antes de inserir.
/// </summary>
public class M002_SeedCatalogs : IMigration
{
  public string Version => "1.1.0";
  public string Name => "Seed: catalogos globais, projeto e admin de bootstrap";

  private static readonly string[] CatalogFiles =
  [
    "roles.json",
    "llm_providers.json",
    "prerequisites.json",
    "mcp_servers.json",
    "tools.json",
    "prompt_forms.json",
    "shared_instructions.json",
    "skills.json",
    "agents.json",
    "workflows.json"
  ];

  private static readonly Guid BootstrapProjectId = new("11111111-1111-1111-1111-111111111111");
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");
  private static readonly Guid AdminMembershipId = new("33333333-3333-3333-3333-333333333333");
  private static readonly Guid AdminRoleLinkId = new("44444444-4444-4444-4444-444444444444");

  private const string GlobalAdministratorRoleCode = "administrador-global";
  private const string DefaultAdminEmail = "admin@workflow-ai.local";
  private const string DefaultAdminDisplayName = "Administrador";
  private const string DefaultPasswordWhenEnvMissing = "ChangeMe!2026";
  private const string DefaultProjectName = "WorkflowAI";
  private const string DefaultProjectSlug = "workflowai";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    foreach (var file in CatalogFiles)
    {
      var collectionName = Path.GetFileNameWithoutExtension(file);
      var documents = SeedResources.ReadArray(file).OfType<BsonDocument>().ToList();
      var collection = db.GetCollection<BsonDocument>(collectionName);

      foreach (var document in documents)
      {
        var filter = Builders<BsonDocument>.Filter.Eq("_id", document["_id"]);
        await collection.ReplaceOneAsync(filter, document, new ReplaceOptions { IsUpsert = true });
      }

      Console.WriteLine($"  [OK] {collectionName}: {documents.Count} documentos.");
    }

    var projectId = await EnsureBootstrapProjectAsync(db);
    await EnsureAdminUserAsync(db, projectId);
  }

  private static async Task<BsonBinaryData> EnsureBootstrapProjectAsync(IMongoDatabase db)
  {
    var projects = db.GetCollection<BsonDocument>("projects");
    var seedId = ToCsuuid(BootstrapProjectId);

    var byId = await projects.Find(Builders<BsonDocument>.Filter.Eq("_id", seedId)).FirstOrDefaultAsync();
    if (byId != null)
    {
      Console.WriteLine($"  [SKIP] projeto de bootstrap ja existe (id={BootstrapProjectId}).");
      return seedId;
    }

    var slug = Environment.GetEnvironmentVariable("INITIAL_PROJECT_SLUG") ?? DefaultProjectSlug;
    var name = Environment.GetEnvironmentVariable("INITIAL_PROJECT_NAME") ?? DefaultProjectName;

    var bySlug = await projects.Find(Builders<BsonDocument>.Filter.Eq("slug", slug)).FirstOrDefaultAsync();
    if (bySlug != null)
    {
      Console.WriteLine($"  [SKIP] projeto com slug '{slug}' ja existe; o admin sera vinculado a ele.");
      return bySlug["_id"].AsBsonBinaryData;
    }

    var now = DateTime.UtcNow;
    var project = new BsonDocument
    {
      { "_id", seedId },
      { "name", name },
      { "slug", slug },
      { "description", "Projeto criado pela carga inicial." },
      { "isActive", true },
      { "createdAt", now },
      { "updatedAt", BsonNull.Value },
      { "createdBy", ToCsuuid(AdminUserId) },
      { "updatedBy", BsonNull.Value },
      { "subProjects", new BsonArray() }
    };

    await projects.InsertOneAsync(project);
    Console.WriteLine($"  [OK] projeto de bootstrap '{name}' ({slug}) criado.");
    return seedId;
  }

  private static async Task EnsureAdminUserAsync(IMongoDatabase db, BsonBinaryData projectId)
  {
    var users = db.GetCollection<BsonDocument>("users");
    var userId = ToCsuuid(AdminUserId);

    var existing = await users.Find(Builders<BsonDocument>.Filter.Eq("_id", userId)).FirstOrDefaultAsync();
    if (existing != null)
    {
      Console.WriteLine($"  [SKIP] usuario admin de bootstrap ja existe (id={AdminUserId}).");
      return;
    }

    var email = (Environment.GetEnvironmentVariable("INITIAL_ADMIN_EMAIL") ?? DefaultAdminEmail)
      .ToLowerInvariant();

    var password = Environment.GetEnvironmentVariable("INITIAL_ADMIN_PASSWORD");
    if (string.IsNullOrWhiteSpace(password))
    {
      password = DefaultPasswordWhenEnvMissing;
      Console.WriteLine(
        $"  [WARN] INITIAL_ADMIN_PASSWORD nao definida. Usando default '{password}'. TROCAR no primeiro login.");
    }

    var hasher = new PasswordHasher<User>();
    var sentinel = User.CreateLocal(email, DefaultAdminDisplayName, "_");
    var passwordHash = hasher.HashPassword(sentinel, password);

    var globalAdminRoleId = ResolveGlobalAdministratorRoleId();
    var now = DateTime.UtcNow;

    var membership = new BsonDocument
    {
      { "_id", ToCsuuid(AdminMembershipId) },
      { "projectId", projectId },
      { "email", email },
      { "passwordHash", passwordHash },
      { "googleId", BsonNull.Value },
      { "displayName", DefaultAdminDisplayName },
      { "isActive", true },
      { "isPendingRelease", false },
      { "passwordSetupTokenHash", BsonNull.Value },
      { "passwordSetupTokenExpiresAt", BsonNull.Value },
      { "settings", BsonNull.Value },
      { "createdAt", now },
      { "lastLoginAt", BsonNull.Value },
      {
        "roleIds", new BsonArray
        {
          new BsonDocument { { "_id", ToCsuuid(AdminRoleLinkId) }, { "roleId", globalAdminRoleId } }
        }
      },
      { "squadIds", new BsonArray() },
      { "subProjectPaths", new BsonArray() },
      { "llmProviders", new BsonArray() },
      { "mcpServers", new BsonArray() }
    };

    var user = new BsonDocument
    {
      { "_id", userId },
      { "createdAt", now },
      { "defaultLlmProviderId", BsonNull.Value },
      { "lastLoginAt", BsonNull.Value },
      { "projects", new BsonArray { membership } },
      { "resolvedToolPaths", new BsonDocument() }
    };

    await users.InsertOneAsync(user);
    Console.WriteLine($"  [OK] admin '{email}' criado com papel Administrador Global.");
  }

  /// <summary>
  /// Pega o id do papel Administrador Global do proprio <c>roles.json</c>, em vez
  /// de repetir o Guid aqui: um id hardcoded que divergisse do seed criaria uma
  /// membership apontando para papel inexistente, e o admin nasceria sem permissao.
  /// </summary>
  private static BsonBinaryData ResolveGlobalAdministratorRoleId()
  {
    var role = SeedResources.ReadArray("roles.json")
      .OfType<BsonDocument>()
      .FirstOrDefault(r => r.GetValue("code", BsonNull.Value) == GlobalAdministratorRoleCode)
      ?? throw new InvalidOperationException(
        $"Papel '{GlobalAdministratorRoleCode}' ausente em Seed/roles.json — o admin ficaria sem permissao.");

    return role["_id"].AsBsonBinaryData;
  }

  private static BsonBinaryData ToCsuuid(Guid value)
    => new(value, GuidRepresentation.CSharpLegacy);

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    foreach (var file in CatalogFiles)
    {
      var collectionName = Path.GetFileNameWithoutExtension(file);
      var ids = SeedResources.ReadArray(file).OfType<BsonDocument>().Select(d => d["_id"]).ToArray();
      await db.GetCollection<BsonDocument>(collectionName)
        .DeleteManyAsync(Builders<BsonDocument>.Filter.In("_id", ids));
    }

    await db.GetCollection<BsonDocument>("users")
      .DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", ToCsuuid(AdminUserId)));
    await db.GetCollection<BsonDocument>("projects")
      .DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", ToCsuuid(BootstrapProjectId)));
  }
}
