using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Scripts de banco editaveis no Portal e executados pelas tools <c>db_script_*</c> de
/// <c>mongodb-dev</c> e <c>mongodb-prod</c>.
///
/// <list type="number">
/// <item>Indices de <c>db_scripts</c>, <c>db_script_versions</c> e <c>db_script_runs</c>.</item>
/// <item>Carga dos 46 scripts do repositorio <c>hr-peoplebudget-workflow</c> (sem as 4 copias
/// duplicadas) no projeto HR PeopleBudget, INATIVOS, com o mongosh original em
/// <c>legacySource</c>: a conversao para passos com placeholder e feita no Portal.</item>
/// <item>Dois ja convertidos e ativos, como modelo: a extracao <c>Lista_Simulacao_Gestor</c> e a
/// exclusao da TurnoverCurve com empresas diferentes (escrita com backup e dry-run).</item>
/// <item>Tools <c>db_script_*</c> no catalogo e nos servidores por ambiente ja existentes (os
/// novos ganham pelo cadastro do ambiente).</item>
/// <item>Skill <c>execute-scripts-db</c> e agente <c>ExecuteScriptsDB</c> no projeto.</item>
/// </list>
///
/// Idempotente: script com a mesma chave nao e sobrescrito, para nao desfazer conversao feita no
/// Portal.
/// </summary>
public sealed partial class M062_DbScripts : IMigration
{
  public string Version => "1.61.0";
  public string Name => "Scripts de banco: cadastro, carga do hr-peoplebudget-workflow, tools, skill e agente ExecuteScriptsDB";

  private const string ProjectSlug = "hr-peoplebudget";
  private const string SkillName = "execute-scripts-db";
  private const string AgentName = "ExecuteScriptsDB";
  public static readonly Guid SystemUser = new("22222222-2222-2222-2222-222222222222");

  private static readonly (string Name, string Description)[] Tools =
  [
    ("db_script_list", "Lista os scripts de banco cadastrados no Portal"),
    ("db_script_get", "Detalha um script de banco: parametros e passos"),
    ("db_script_run", "Executa um script de banco em background (extracao CSV, dry-run ou apply)"),
    ("db_script_run_wait", "Aguarda o proximo multiplo de 5% da execucao do script"),
    ("db_script_run_cancel", "Cancela a execucao de um script"),
  ];

  [GeneratedRegex("[^a-z0-9]+")]
  private static partial Regex NonSlug();

  [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
  private static partial Regex CamelBoundary();

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    await CreateIndexesAsync(db);
    await RegisterToolsAsync(db, now);

    var project = await db.GetCollection<BsonDocument>("projects").Find(new BsonDocument("slug", ProjectSlug)).FirstOrDefaultAsync();
    if (project is null)
    {
      Console.WriteLine($"  [SKIP] projeto '{ProjectSlug}' nao existe neste banco: sem carga de scripts, skill e agente.");
      return;
    }
    var projectId = project["_id"];

    await SeedScriptsAsync(db, projectId, now);
    var skillId = await SeedSkillAsync(db, projectId, now);
    await SeedAgentAsync(db, projectId, skillId, now);
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new InvalidOperationException("Rollback apagaria scripts convertidos e o historico de execucoes; exige plano explicito.");

  private static async Task CreateIndexesAsync(IMongoDatabase db)
  {
    await db.GetCollection<BsonDocument>("db_scripts").Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      new BsonDocument { { "projectId", 1 }, { "key", 1 } }, new CreateIndexOptions { Unique = true }));
    await db.GetCollection<BsonDocument>("db_script_versions").Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      new BsonDocument { { "scriptId", 1 }, { "version", -1 } }));
    await db.GetCollection<BsonDocument>("db_script_runs").Indexes.CreateManyAsync([
      new CreateIndexModel<BsonDocument>(new BsonDocument { { "projectId", 1 }, { "createdAt", -1 } }),
      new CreateIndexModel<BsonDocument>(new BsonDocument { { "scriptId", 1 }, { "createdAt", -1 } }),
      new CreateIndexModel<BsonDocument>(new BsonDocument { { "host", 1 }, { "status", 1 } })]);
  }

  private static async Task RegisterToolsAsync(IMongoDatabase db, DateTime now)
  {
    var tools = db.GetCollection<BsonDocument>("tools");
    foreach (var (name, description) in Tools)
      await tools.UpdateOneAsync(new BsonDocument("name", name), Builders<BsonDocument>.Update
        .SetOnInsert("_id", Id()).SetOnInsert("name", name).SetOnInsert("displayName", name)
        .SetOnInsert("content", $"Scripts de banco: {description}. Ambiente = servidor chamado (mongodb-dev ou mongodb-prod).")
        .SetOnInsert("whenToUse", string.Empty).SetOnInsert("example", string.Empty)
        .SetOnInsert("createdBy", Id(SystemUser)).SetOnInsert("projectId", BsonNull.Value)
        .SetOnInsert("createdAt", now).SetOnInsert("isActive", true),
        new UpdateOptions { IsUpsert = true });

    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    var updated = 0;
    foreach (var server in await servers.Find(Builders<BsonDocument>.Filter.Exists("environment.PRODUCT_DB_ENVIRONMENT")).ToListAsync())
    {
      var entries = server.GetValue("tools", new BsonArray()).AsBsonArray;
      var added = false;
      foreach (var (name, description) in Tools)
      {
        if (entries.OfType<BsonDocument>().Any(t => t.GetValue("name", string.Empty) == name)) continue;
        entries.Add(new BsonDocument { { "_id", Id() }, { "mcpServerId", server["_id"] }, { "name", name },
          { "description", description }, { "isEnabled", true }, { "requires", new BsonArray() } });
        added = true;
      }
      if (!added) continue;
      await servers.UpdateOneAsync(new BsonDocument("_id", server["_id"]),
        Builders<BsonDocument>.Update.Set("tools", entries).Set("updatedAt", now));
      updated++;
    }
    Console.WriteLine($"  [OK] tools db_script_* no catalogo; {updated} servidor(es) de banco por ambiente atualizado(s).");
  }

  private static async Task SeedScriptsAsync(IMongoDatabase db, BsonValue projectId, DateTime now)
  {
    var scripts = db.GetCollection<BsonDocument>("db_scripts");
    var versions = db.GetCollection<BsonDocument>("db_script_versions");
    var resources = typeof(M062_DbScripts).Assembly.GetManifestResourceNames();
    var legacy = resources.Where(r => r.StartsWith("db-script:", StringComparison.Ordinal))
      .ToDictionary(r => r["db-script:".Length..].Replace('\\', '/'), r => r, StringComparer.Ordinal);
    var definitions = resources.Where(r => r.StartsWith("db-script-def:", StringComparison.Ordinal))
      .Select(r => (Slug: Path.GetFileNameWithoutExtension(r["db-script-def:".Length..]), Doc: BsonDocument.Parse(SeedResources.ReadResourceText(r))))
      .ToList();
    var converted = definitions.Select(d => d.Doc["legacy"].AsString).ToHashSet(StringComparer.Ordinal);

    int inserted = 0, skipped = 0;
    foreach (var (slug, def) in definitions)
    {
      var path = def["legacy"].AsString;
      var key = Truncate($"{CategorySlug(Category(path))}.{slug}", 120);
      var source = legacy.TryGetValue(path, out var resource) ? SeedResources.ReadResourceText(resource) : null;
      var doc = Script(projectId, key, def["name"].AsString, def["description"].AsString, Category(path), true,
        def["capabilities"].AsBsonArray, def["environments"].AsBsonArray, def["parameters"].AsBsonArray,
        new BsonArray(def["steps"].AsBsonArray.OfType<BsonDocument>().Select(Step)), source, now);
      if (await InsertIfMissingAsync(scripts, versions, doc, now)) inserted++; else skipped++;
    }

    foreach (var (path, resource) in legacy.OrderBy(p => p.Key, StringComparer.Ordinal))
    {
      if (converted.Contains(path)) continue;
      var category = Category(path);
      var file = Path.GetFileNameWithoutExtension(path);
      var key = Truncate($"{CategorySlug(category)}.{Slug(file)}", 120);
      var doc = Script(projectId, key, file.Replace('_', ' '), $"Importado de Scripts/{path}. Converter no Portal antes de ativar.",
        category, false, new BsonArray { "read", "extraction" }, new BsonArray { "dev", "prod" }, new BsonArray(), new BsonArray(),
        SeedResources.ReadResourceText(resource), now);
      if (await InsertIfMissingAsync(scripts, versions, doc, now)) inserted++; else skipped++;
    }
    Console.WriteLine($"  [OK] scripts de banco: {inserted} carregado(s), {skipped} ja existia(m) e foram preservados.");
  }

  public static async Task<bool> InsertIfMissingAsync(
    IMongoCollection<BsonDocument> scripts, IMongoCollection<BsonDocument> versions, BsonDocument doc, DateTime now)
  {
    var filter = new BsonDocument { { "projectId", doc["projectId"] }, { "key", doc["key"] } };
    if (await scripts.Find(filter).AnyAsync()) return false;
    await scripts.InsertOneAsync(doc);
    await versions.InsertOneAsync(new BsonDocument
    {
      { "_id", Id() }, { "scriptId", doc["_id"] }, { "version", 1 }, { "snapshot", doc },
      { "changedBy", Id(SystemUser) }, { "changedAt", now },
    });
    return true;
  }

  public static BsonDocument Script(BsonValue projectId, string key, string name, string description, string category, bool active,
    BsonArray capabilities, BsonArray environments, BsonArray parameters, BsonArray steps, string? legacySource, DateTime now) => new()
  {
    { "_id", Id() }, { "projectId", projectId }, { "key", key }, { "name", name }, { "description", description },
    { "category", category }, { "version", 1 }, { "isActive", active }, { "capabilities", capabilities },
    { "environments", environments },
    { "parameters", new BsonArray(parameters.OfType<BsonDocument>().Select(p => new BsonDocument
      {
        { "name", p["name"] }, { "type", p["type"] }, { "required", p.GetValue("required", false) },
        { "label", p.GetValue("label", BsonNull.Value) }, { "description", p.GetValue("description", BsonNull.Value) },
      })) },
    { "steps", steps }, { "legacySource", legacySource is null ? BsonNull.Value : legacySource },
    { "createdBy", Id(SystemUser) }, { "createdAt", now }, { "updatedBy", Id(SystemUser) }, { "updatedAt", now },
  };

  /// <summary>Pipeline, filtro e update vao como o TEXTO JSON que o Portal edita.</summary>
  public static BsonDocument Step(BsonDocument step) => new()
  {
    { "id", step["id"] }, { "kind", step["kind"] }, { "collection", step["collection"] },
    { "pipeline", Json(step.GetValue("pipeline", BsonNull.Value)) },
    { "filter", Json(step.GetValue("filter", BsonNull.Value)) },
    { "update", Json(step.GetValue("update", BsonNull.Value)) },
    { "columns", step.GetValue("columns", BsonNull.Value) },
  };

  private static BsonValue Json(BsonValue value)
    => value.IsBsonNull ? BsonNull.Value : value.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson, Indent = true });

  private static async Task<BsonValue> SeedSkillAsync(IMongoDatabase db, BsonValue projectId, DateTime now)
  {
    var skills = db.GetCollection<BsonDocument>("skills");
    var content = SeedResources.ReadResourceText($"skill-content:{SkillName}.SKILL.txt");
    var existing = await skills.Find(new BsonDocument("name", SkillName)).FirstOrDefaultAsync();
    var skillId = existing?.GetValue("_id") ?? Id();
    await skills.UpdateOneAsync(new BsonDocument("name", SkillName), Builders<BsonDocument>.Update
      .Set("content", content)
      .Set("description", "Executar scripts de banco do Portal em DEV ou PROD: extracao CSV, dry-run e apply, com progresso a cada 5%.")
      .Set("displayName", "Executar Scripts de Banco").Set("isActive", true).Set("updatedAt", now)
      .SetOnInsert("_id", skillId).SetOnInsert("name", SkillName).SetOnInsert("category", "Database")
      .SetOnInsert("mCPServerName", BsonNull.Value).SetOnInsert("mCPToolName", BsonNull.Value)
      .SetOnInsert("autoInvoke", false).SetOnInsert("isReadOnly", false)
      .SetOnInsert("requires", new BsonArray { $"project:{ProjectSlug}" }).SetOnInsert("projectId", projectId)
      .SetOnInsert("parameters", new BsonArray()).SetOnInsert("attachments", new BsonArray())
      .SetOnInsert("provenance", BsonNull.Value).SetOnInsert("createdAt", now).SetOnInsert("createdBy", Id(SystemUser)),
      new UpdateOptions { IsUpsert = true });
    Console.WriteLine($"  [OK] skill '{SkillName}' cadastrada no projeto {ProjectSlug}.");
    return skillId;
  }

  private static async Task SeedAgentAsync(IMongoDatabase db, BsonValue projectId, BsonValue skillId, DateTime now)
  {
    var agents = db.GetCollection<BsonDocument>("agents");
    var source = await agents.Find(new BsonDocument("name", "MongoDbSpecialist")).FirstOrDefaultAsync()
      ?? await agents.Find(new BsonDocument("name", "ExpertDeveloper")).FirstOrDefaultAsync();
    if (source is null)
    {
      Console.WriteLine($"  [SKIP] sem agente modelo (MongoDbSpecialist/ExpertDeveloper): '{AgentName}' nao criado.");
      return;
    }

    var toolNames = Tools.Select(t => t.Name).Append("product_db_list_tenants").ToArray();
    var toolDocs = await db.GetCollection<BsonDocument>("tools").Find(Builders<BsonDocument>.Filter.In("name", toolNames)).ToListAsync();
    var existing = await agents.Find(new BsonDocument("name", AgentName)).FirstOrDefaultAsync();
    var agent = existing ?? source.DeepClone().AsBsonDocument;
    agent["_id"] = existing?.GetValue("_id") ?? Id();
    agent["name"] = AgentName;
    agent["displayName"] = "Scripts de Banco";
    agent["description"] = "Executa os scripts de banco cadastrados no Portal em DEV ou PROD: pergunta o script, o ambiente e os parametros, extrai CSV e corrige dados com dry-run e apply.";
    agent["projectId"] = projectId;
    agent["isActive"] = true;
    agent["promptFormId"] = BsonNull.Value;
    agent["promptFormIdWhenRefined"] = BsonNull.Value;
    agent["subProjectScope"] = BsonNull.Value;
    if (existing is null) agent["createdAt"] = now;
    agent["sectionData"] = new BsonDocument();
    agent["fields"] = new BsonArray();
    agent["outputs"] = new BsonArray();
    agent["subAgentIds"] = new BsonArray();
    agent["skills"] = new BsonArray { Assignment("skillId", skillId, projectId, now) };
    agent["tools"] = new BsonArray(toolDocs.Select(t => Assignment("toolId", t["_id"], projectId, now)));
    agent["instructions"] = new BsonArray
    {
      new BsonDocument
      {
        { "_id", Id() }, { "category", "persona" }, { "order", 1 }, { "projectId", projectId },
        { "content", "Voce e ExecuteScriptsDB. Ao ser invocado, pergunte primeiro: \"Qual script voce quer executar?\" e \"Iremos executar em DEV ou PROD?\". "
          + "Siga a skill execute-scripts-db: peca so os parametros do script (CompanyGroupId, TableIndexId, BudgetCycleId e outros que ele declarar), "
          + "pergunte o caminho do arquivo quando nao houver ISSUE, rode em background e informe o progresso a cada 5%. "
          + "Escrita so com dry-run concluido e confirmacao explicita do usuario. Nunca altere dado fora de um script cadastrado." },
      },
    };
    agent["updatedAt"] = now;
    await agents.ReplaceOneAsync(new BsonDocument("name", AgentName), agent, new ReplaceOptions { IsUpsert = true });
    Console.WriteLine($"  [OK] agente '{AgentName}' cadastrado no projeto {ProjectSlug} com {toolDocs.Count} tool(s).");
  }

  private static BsonDocument Assignment(string key, BsonValue id, BsonValue projectId, DateTime now) => new()
  {
    { "_id", Id() }, { key, id }, { "isActive", true }, { "projectId", projectId }, { "createdAt", now }, { "updatedAt", BsonNull.Value },
  };

  public static string Category(string path) => path.Contains('/') ? path[..path.IndexOf('/')] : "Others";

  public static string CategorySlug(string category) => CamelBoundary().Replace(category, "-").ToLowerInvariant();

  public static string Slug(string text)
  {
    var normalized = text.Normalize(NormalizationForm.FormD);
    var builder = new StringBuilder(normalized.Length);
    foreach (var c in normalized)
      if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
    return NonSlug().Replace(builder.ToString().ToLowerInvariant(), "-").Trim('-');
  }

  public static string Truncate(string value, int max) => value.Length <= max ? value : value[..max].TrimEnd('-', '.');

  public static BsonBinaryData Id() => Id(Guid.NewGuid());
  public static BsonBinaryData Id(Guid id) => new(id, GuidRepresentation.CSharpLegacy);
}
