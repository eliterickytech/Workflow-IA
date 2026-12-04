using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Preparacao e entrega diretas pelos implementadores, com cadastro do Portal como fonte.</summary>
public sealed class M081_ImplementerBranchAndDelivery : IMigration
{
  public string Version => "1.80.0";
  public string Name => "Implementadores preparam branch e entregam PR sem depender de outro agente";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var now = DateTime.UtcNow;
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var requiredNames = ImplementerDeliveryPolicy.SharedSkills.Concat(["backend-pr-description", "frontend-pr-description"]);
    var skillDocs = await skills.Find(Builders<BsonDocument>.Filter.In("name", requiredNames)).ToListAsync();
    foreach (var required in new[] { "git-branch-setup", "git-pr-open", "backend-pr-description", "frontend-pr-description" })
      if (!skillDocs.Any(s => s.GetValue("name", "") == required && s.GetValue("isActive", false).ToBoolean()))
        throw new InvalidOperationException($"Habilidade obrigatoria '{required}' ausente/inativa no Portal; nenhuma alteracao aplicada.");
    var ids = skillDocs.Where(s => s.GetValue("isActive", false).ToBoolean())
      .GroupBy(s => s["name"].AsString).ToDictionary(g => g.Key, g => g.First()["_id"]);
    await BackfillProjectCapabilitiesAsync(context.Database, now);

    var agents = context.Database.GetCollection<BsonDocument>("agents");
    foreach (var original in await agents.Find(Builders<BsonDocument>.Filter.In("name", new[] { "ExpertDeveloper", "FrontendSpecialist" })).ToListAsync())
    {
      var updated = original.DeepClone().AsBsonDocument;
      ImplementerDeliveryPolicy.RewriteAgent(updated, ids, now);
      if (updated.Equals(original)) continue;
      updated["updatedAt"] = now;
      if (updated.GetValue("version", BsonNull.Value) is BsonDocument version && version.GetValue("patch", BsonNull.Value).IsNumeric)
        version["patch"] = version["patch"].ToInt32() + 1;
      var result = await agents.ReplaceOneAsync(original, updated);
      if (result.ModifiedCount != 1) throw new InvalidOperationException("Agente alterado concorrentemente; revisar cadastro antes de repetir.");
    }
    foreach (var name in new[] { "git-branch-setup", "git-pr-open" })
    {
      var content = SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt");
      var description = content.Split('\n').Select(l => l.Trim()).First(l => l.StartsWith("description:", StringComparison.Ordinal))["description:".Length..].Trim().Trim('"');
      await skills.UpdateManyAsync(Builders<BsonDocument>.Filter.Eq("name", name) & Builders<BsonDocument>.Filter.Ne("content", content), Builders<BsonDocument>.Update
        .Set("content", content).Set("description", description).Set("updatedAt", now));
    }
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var templateFilter = Builders<BsonDocument>.Filter.Eq("name", AgentPromptTemplateNames.CliStepPreamble);
    foreach (var template in await templates.Find(templateFilter).ToListAsync())
    {
      var content = template.GetValue("content", "").AsString;
      var old = "- NAO abra mesa redonda nem delegue outros passos. Delegacao e operacoes de git somente quando atribuidas a este passo e com capacidade disponivel.";
      var replacement = SeedResources.ReadResourceText("runtime-template:implementer-delivery-contract.md").Trim();
      var rewritten = content.Replace(old, replacement, StringComparison.Ordinal);
      if (!rewritten.Contains(replacement, StringComparison.Ordinal)) rewritten = content.TrimEnd() + "\n" + replacement + "\n";
      if (rewritten == content) continue;
      await templates.UpdateOneAsync(template, Builders<BsonDocument>.Update.Set("content", rewritten)
        .Set("version", M027_LeanTechnicalRefinement.NextTemplateVersion(template.GetValue("version", BsonNull.Value))).Set("updatedAt", now));
    }
  }

  private static async Task BackfillProjectCapabilitiesAsync(IMongoDatabase database, DateTime now)
  {
    var projects = database.GetCollection<BsonDocument>("projects");
    var users = database.GetCollection<BsonDocument>("users");
    var missing = Builders<BsonDocument>.Filter.Eq("tracker", BsonNull.Value) | Builders<BsonDocument>.Filter.Eq("repository", BsonNull.Value);
    foreach (var project in await projects.Find(missing).ToListAsync())
    {
      var memberships = await users.Find(new BsonDocument("projects.projectId", project["_id"]))
        .Project(new BsonDocument { { "_id", 0 }, { "projects.projectId", 1 }, { "projects.settings.tracker.provider", 1 }, { "projects.settings.repository.provider", 1 } }).ToListAsync();
      var settings = memberships.SelectMany(u => u.GetValue("projects", new BsonArray()).AsBsonArray.OfType<BsonDocument>())
        .Where(m => m.GetValue("projectId", BsonNull.Value).Equals(project["_id"]))
        .Select(m => m.GetValue("settings", new BsonDocument()).AsBsonDocument).ToList();
      var update = new BsonDocument();
      foreach (var field in new[] { "tracker", "repository" })
      {
        if (!project.GetValue(field, BsonNull.Value).IsBsonNull) continue;
        var values = settings.Select(s => s.GetValue(field, new BsonDocument()))
          .OfType<BsonDocument>().Select(s => s.GetValue("provider", BsonNull.Value))
          .Where(v => v.IsString).Select(v => v.AsString).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (values.Count != 1) continue;
        var allowed = field == "tracker" ? Enum.GetNames<ETrackerProvider>() : Enum.GetNames<ERepositoryProvider>();
        var canonical = allowed.SingleOrDefault(v => string.Equals(v, values[0], StringComparison.OrdinalIgnoreCase));
        if (canonical is not null) update[field] = canonical;
      }
      if (update.ElementCount == 0) continue;
      update["updatedAt"] = now;
      await projects.UpdateOneAsync(project, new BsonDocument("$set", update));
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Restaurar o snapshot anterior dos cadastros; nao sobrescrever edicoes posteriores do Portal.");
}
