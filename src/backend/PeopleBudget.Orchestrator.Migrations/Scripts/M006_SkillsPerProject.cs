using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Skills por projeto (RIC-281). Quatro ajustes, todos idempotentes:
///
/// 1. Indice de <c>skills</c>: o nome deixa de ser unico no mundo e passa a ser unico por
///    (projeto, nome) — <c>jira-connector</c> pode existir compartilhada e, noutro projeto,
///    com texto proprio.
/// 2. <c>jira-search</c>, <c>jira-get-issue</c> e <c>jira-add-comment</c> ganham
///    <c>tracker:jira</c> em <c>requires</c>: estavam universais e iam para projeto Linear.
/// 3. Anexos: os arquivos auxiliares que viviam versionados em <c>.ai/_shared/skills/</c>
///    (templates, referencias, <c>agents/openai.yaml</c>) entram no documento da skill, porque a
///    pasta deixou de ser versionada e passou a ser projecao do banco por projeto.
/// 4. Projetos sem tracker/repositorio declarados herdam o provedor mais comum entre as
///    configuracoes pessoais dos seus membros — a escolha ja existia, so estava na pessoa
///    errada.
/// </summary>
public class M006_SkillsPerProject : IMigration
{
  public string Version => "1.5.0";
  public string Name => "Skills por projeto: indice (projeto, nome), requires do Jira, anexos e capacidades do projeto";

  private const string LegacyIndex = "idx_skills_name";
  private const string ProjectNameIndex = "ux_skills_project_name";

  private static readonly string[] JiraSkills = ["jira-search", "jira-get-issue", "jira-add-comment"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var skills = db.GetCollection<BsonDocument>("skills");

    await ReplaceNameIndexAsync(skills);
    await EnsureJiraRequiresAsync(skills);
    await SkillSeedAttachments.AttachMissingAsync(skills);
    await InheritProjectCapabilitiesAsync(db);
    await RewriteLegacyPathsAsync(skills, "content");
    await RewriteLegacyPathsAsync(db.GetCollection<BsonDocument>("prompt_templates"), "content");
  }

  /// <summary>Texto das skills e dos templates que cita <c>.ai/_shared/skills/</c> passa a citar
  /// <c>.ai/&lt;slug&gt;/skills/</c>. Sem isto o agente leria, no proprio SKILL.md, uma instrucao
  /// para abrir uma pasta que nao existe mais. Banco e a verdade: o arquivo em disco e
  /// reprojetado na proxima sincronizacao.</summary>
  private static async Task RewriteLegacyPathsAsync(IMongoCollection<BsonDocument> collection, string field)
  {
    const string legacy = ".ai/_shared/skills/";
    const string current = ".ai/<slug>/skills/";

    var filter = Builders<BsonDocument>.Filter.Regex(field, new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(legacy)));
    var rewritten = 0;
    foreach (var document in await collection.Find(filter).ToListAsync())
    {
      var text = document.GetValue(field, BsonNull.Value);
      if (!text.IsString)
        continue;

      await collection.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", document["_id"]),
        Builders<BsonDocument>.Update.Set(field, text.AsString.Replace(legacy, current, StringComparison.Ordinal)));
      rewritten++;
    }

    Console.WriteLine($"  [OK] {rewritten} documento(s) de {collection.CollectionNamespace.CollectionName} com caminho de skill atualizado.");
  }

  private static async Task ReplaceNameIndexAsync(IMongoCollection<BsonDocument> skills)
  {
    var existing = (await (await skills.Indexes.ListAsync()).ToListAsync())
      .Select(i => i["name"].AsString)
      .ToHashSet(StringComparer.Ordinal);

    if (existing.Contains(LegacyIndex))
    {
      await skills.Indexes.DropOneAsync(LegacyIndex);
      Console.WriteLine($"  [OK] indice {LegacyIndex} (nome unico global) removido.");
    }

    await skills.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("projectId").Ascending("name"),
      new CreateIndexOptions { Name = ProjectNameIndex, Unique = true }));
    Console.WriteLine($"  [OK] indice {ProjectNameIndex} (projeto, nome) garantido.");
  }

  private static async Task EnsureJiraRequiresAsync(IMongoCollection<BsonDocument> skills)
  {
    var filter = Builders<BsonDocument>.Filter.In("name", JiraSkills);
    var update = Builders<BsonDocument>.Update.AddToSet("requires", "tracker:jira");
    var result = await skills.UpdateManyAsync(filter, update);
    Console.WriteLine($"  [OK] tracker:jira garantido em {result.MatchedCount} skill(s) de Jira ({result.ModifiedCount} alterada(s)).");
  }

  /// <summary>Tracker e repositorio do projeto = provedor mais comum entre os membros que os
  /// configuraram. Projeto que ja declarou nao e tocado.</summary>
  private static async Task InheritProjectCapabilitiesAsync(IMongoDatabase db)
  {
    var projects = db.GetCollection<BsonDocument>("projects");
    var users = db.GetCollection<BsonDocument>("users");
    var allUsers = await users.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();

    var updated = 0;
    foreach (var project in await projects.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var projectId = project["_id"];
      var hasTracker = project.TryGetValue("tracker", out var t) && !t.IsBsonNull;
      var hasRepository = project.TryGetValue("repository", out var r) && !r.IsBsonNull;
      if (hasTracker && hasRepository)
        continue;

      var memberships = allUsers
        .SelectMany(u => u.TryGetValue("projects", out var list) && list is BsonArray arr ? arr.OfType<BsonDocument>() : [])
        .Where(m => m.TryGetValue("projectId", out var pid) && pid == projectId)
        .Select(m => m.TryGetValue("settings", out var s) && s is BsonDocument settings ? settings : null)
        .Where(s => s is not null)
        .ToList();

      var update = Builders<BsonDocument>.Update.Combine();
      var changed = false;

      if (!hasTracker && MostCommon(memberships!, "tracker") is { } tracker)
      {
        update = update.Set("tracker", tracker);
        changed = true;
      }

      if (!hasRepository && MostCommon(memberships!, "repository") is { } repository)
      {
        update = update.Set("repository", repository);
        changed = true;
      }

      if (!changed)
        continue;

      await projects.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", projectId), update);
      updated++;
    }

    Console.WriteLine($"  [OK] {updated} projeto(s) herdaram tracker/repositorio das configuracoes dos membros.");
  }

  private static string? MostCommon(IEnumerable<BsonDocument> settings, string section)
    => settings
      .Select(s => s.TryGetValue(section, out var block) && block is BsonDocument doc && doc.TryGetValue("provider", out var provider) && provider.IsString
        ? provider.AsString
        : null)
      .Where(provider => !string.IsNullOrWhiteSpace(provider))
      .GroupBy(provider => provider!, StringComparer.OrdinalIgnoreCase)
      .OrderByDescending(g => g.Count())
      .ThenBy(g => g.Key, StringComparer.Ordinal)
      .Select(g => g.Key)
      .FirstOrDefault();

  /// <summary>Volta o indice de nome unico global. Anexos, requires e capacidades ficam: sao
  /// dados cadastrais, nao estrutura.</summary>
  public async Task DownAsync(IMongoMigrationContext context)
  {
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    try
    {
      await skills.Indexes.DropOneAsync(ProjectNameIndex);
    }
    catch (MongoCommandException)
    {
      Console.WriteLine($"  [SKIP] indice {ProjectNameIndex} ja ausente.");
    }

    await skills.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("name"),
      new CreateIndexOptions { Name = LegacyIndex, Unique = true }));
  }
}
